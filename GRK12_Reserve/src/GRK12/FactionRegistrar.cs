using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// Registers the GRK-12 faction and its Mars station using the same
    /// runtime registration points used by existing Quasimorph 1.0.3 mods.
    /// Existing vanilla descriptors are borrowed as temporary visual assets;
    /// the faction and station records themselves are new.
    /// </summary>
    internal static class FactionRegistrar
    {
        internal const string FactionId = "grk12_reserve";
        internal const string AllianceId = "grk12_reserve_alliance";
        internal const string StationId = "grk12_mars_pole";

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string StationLogoFileName = "grk12_station_emblem.png";

        private static Texture2D _stationLogoTexture;
        private static Sprite _stationLogoSprite;
        private static bool _stationLogoLoadAttempted;

        internal static void RegisterFactionCoreEarly()
        {
            // The faction record and its alliance/descriptor must exist before the
            // game's faction runtime is constructed. Data.Portraits is optional here:
            // its registry may be populated later, so portrait failure must not block
            // the faction's identity from being registered.
            RegisterAlliance();
            EnsureAllianceCoreReady();

            RegisterFaction();
            EnsureFactionCoreReady();

            // Try to install the fixed portrait early when possible, but keep it
            // isolated from the faction core. AfterBootstrap retries it once all
            // registries are available and before the main menu is shown.
            RunRegistrationStage("early optional faction portrait", RegisterFactionPortrait);

            bool portraitRecordExists = false;
            bool portraitDescriptorExists = false;
            try
            {
                portraitRecordExists = Data.Portraits.GetRecord("faction_" + FactionId) != null;
                portraitDescriptorExists =
                    Data.Descriptors["portraits"].GetDescriptor("faction_" + FactionId) != null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Portrait registry is not ready during AfterConfigsLoaded; it will be retried after bootstrap. " + exception.Message);
            }

            SafeDiagnosticMark("EarlyFactionCoreRegistration",
                "phase=AfterConfigsLoaded; factionExists=True; factionDescriptorExists=True;"
                + " allianceExists=True; allianceDescriptorExists=True; enabled=True;"
                + " allianceLink=" + AllianceId
                + "; portraitRecordExists=" + portraitRecordExists
                + "; portraitDescriptorExists=" + portraitDescriptorExists + ".");
            Debug.Log("[GRK-12] Faction core and alliance registered before runtime bootstrap.");
        }

        internal static void RegisterFactionAndMarsStation(string modContentPath)
        {
            // No one-shot completion flag: every stage is idempotent and a later
            // invocation must be able to repair a station, reward table or descriptor
            // left incomplete by an earlier exception.
            RunRegistrationStage("station logo load", delegate { LoadStationLogo(modContentPath); });
            RunRegistrationStage("alliance repair", RegisterAlliance);
            if (!IsAllianceCoreReady())
            {
                Debug.LogError("[GRK-12] Alliance core is incomplete after bootstrap; faction and dependent stages are skipped.");
                SafeDiagnosticMark("FactionRegistration", "FAILED: alliance record/descriptor/content descriptor incomplete.");
                return;
            }

            RunRegistrationStage("faction core repair", RegisterFaction);
            if (!IsFactionCoreReady())
            {
                Debug.LogError("[GRK-12] Faction core is incomplete after its repair stage. Station, rewards and drops are skipped.");
                SafeDiagnosticMark("FactionRegistration", "FAILED: faction record/descriptor/content descriptor or alliance link incomplete.");
                return;
            }

            // The fixed portrait is visual metadata, not faction identity. Retry it
            // after bootstrap, but do not suppress an otherwise valid faction if a
            // portrait descriptor is unavailable in this game build.
            RunRegistrationStage("faction portrait repair", RegisterFactionPortrait);
            bool portraitReady = IsFactionPortraitReady();
            if (!portraitReady)
            {
                Debug.LogWarning("[GRK-12] Faction core is valid, but its fixed portrait is unavailable; the faction will remain registered.");
                SafeDiagnosticMark("FactionPortrait", "OPTIONAL: portrait record/descriptor/content descriptor incomplete after bootstrap.");
            }

            RunRegistrationStage("faction/station emblem", ApplyFactionLogos);
            RunRegistrationStage("faction questline", RegisterFactionQuestline);
            RunRegistrationStage("Mars surface station", RegisterMarsStation);
            RunRegistrationStage("faction rewards", RegisterFactionRewards);
            RunRegistrationStage("unit drops", RegisterUnitDrops);

            SafeDiagnosticMark("FactionRegistration",
                "SUCCESS: faction and alliance core validated; portraitAvailable=" + portraitReady
                + "; station/reward stages attempted independently.");
            bool stationExists = false;
            try { stationExists = Data.Stations.GetRecord(StationId) != null; } catch { }
            Debug.Log("[GRK-12] Faction registration pass completed. Faction exists: "
                + (Data.Factions.GetRecord(FactionId) != null)
                + "; portrait available: " + portraitReady
                + "; station exists: " + stationExists + ".");
        }

        private static void RunRegistrationStage(string stageName, Action action)
        {
            try
            {
                Debug.Log("[GRK-12] Registration stage starting: " + stageName + ".");
                action();
                Debug.Log("[GRK-12] Registration stage completed: " + stageName + ".");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Registration stage failed (" + stageName + "): " + exception);
                SafeDiagnosticMark("RegistrationStageFailed", stageName + " | " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        private static void ApplyFactionLogos()
        {
            FactionDescriptor factionDescriptor =
                Data.Descriptors["factions"].GetDescriptor(FactionId) as FactionDescriptor;
            PortraitDescriptor portrait =
                Data.Descriptors["portraits"].GetDescriptor("faction_" + FactionId) as PortraitDescriptor;

            if (factionDescriptor != null)
            {
                ApplyStationLogoSafely(factionDescriptor, "faction");
            }
            else
            {
                Debug.LogWarning("[GRK-12] Faction descriptor index is missing; faction icon was left unchanged.");
            }

            if (portrait != null)
            {
                ApplyStationLogoSafely(portrait, "faction portrait");
            }
            else
            {
                Debug.LogWarning("[GRK-12] Faction portrait descriptor index is missing; portrait was left unchanged.");
            }
        }

        private static void ApplyStationLogoSafely(object descriptor, string descriptorRole)
        {
            try
            {
                ApplyStationLogoToDescriptor(descriptor, descriptorRole);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Could not apply station emblem to " + descriptorRole
                    + "; keeping the original visual. " + exception);
            }
        }

        private static void RegisterAlliance()
        {
            AllianceRecord existingRecord = Data.Alliances.GetRecord(AllianceId);
            object indexedObject = Data.Descriptors["alliances"].GetDescriptor(AllianceId);
            AllianceDescriptor indexedDescriptor = indexedObject as AllianceDescriptor;
            if (indexedObject != null && indexedDescriptor == null)
                throw new InvalidOperationException("Alliance descriptor index '" + AllianceId + "' has an unexpected type: " + indexedObject.GetType().FullName);

            // Keep the record and descriptor index synchronized during retries.
            AllianceDescriptor descriptor = indexedDescriptor;
            if (descriptor == null && existingRecord != null)
                descriptor = existingRecord.ContentDescriptor as AllianceDescriptor;

            if (descriptor == null)
            {
                AllianceDescriptor sourceDescriptor =
                    Data.Descriptors["alliances"].GetDescriptor("Corporation") as AllianceDescriptor;
                if (sourceDescriptor == null)
                    throw new InvalidOperationException("Could not find the vanilla Corporation alliance descriptor.");

                descriptor = UnityEngine.Object.Instantiate(sourceDescriptor);
                if (descriptor == null)
                    throw new InvalidOperationException("Could not clone the vanilla Corporation alliance descriptor.");
            }

            if (existingRecord == null)
            {
                Data.Alliances.AddRecord(AllianceId, new()
                {
                    Id = AllianceId,
                    ContentDescriptor = descriptor,
                    AllowStrife = false,
                    DefaultFactionType = FactionType.Corp,
                    TradeFactionLists = new List<string> { FactionId }
                });
                existingRecord = Data.Alliances.GetRecord(AllianceId);
            }
            else
            {
                existingRecord.ContentDescriptor = descriptor;
                existingRecord.AllowStrife = false;
                existingRecord.DefaultFactionType = FactionType.Corp;
                if (existingRecord.TradeFactionLists == null)
                    existingRecord.TradeFactionLists = new List<string>();
                if (!existingRecord.TradeFactionLists.Contains(FactionId))
                    existingRecord.TradeFactionLists.Add(FactionId);
            }

            if (Data.Descriptors["alliances"].GetDescriptor(AllianceId) == null)
                Data.Descriptors["alliances"].AddDescriptor(AllianceId, descriptor);

            EnsureAllianceCoreReady();
        }

        private static void RegisterFaction()
        {
            FactionRecord existingFaction = Data.Factions.GetRecord(FactionId);
            object indexedObject = Data.Descriptors["factions"].GetDescriptor(FactionId);
            FactionDescriptor indexedDescriptor = indexedObject as FactionDescriptor;
            if (indexedObject != null && indexedDescriptor == null)
                throw new InvalidOperationException("Faction descriptor index '" + FactionId + "' has an unexpected type: " + indexedObject.GetType().FullName);

            // Keep the record and descriptor table pointed at the same ScriptableObject.
            FactionDescriptor factionDescriptor = indexedDescriptor;
            if (factionDescriptor == null && existingFaction != null)
                factionDescriptor = existingFaction.ContentDescriptor as FactionDescriptor;

            if (factionDescriptor == null)
            {
                FactionDescriptor sourceFactionDescriptor =
                    Data.Descriptors["factions"].GetDescriptor("RealWare") as FactionDescriptor;
                if (sourceFactionDescriptor == null)
                    throw new InvalidOperationException("Could not find the vanilla RealWare faction descriptor.");

                factionDescriptor = UnityEngine.Object.Instantiate(sourceFactionDescriptor);
                if (factionDescriptor == null)
                    throw new InvalidOperationException("Could not clone the vanilla RealWare faction descriptor.");
            }

            if (existingFaction == null)
            {
                Data.Factions.AddRecord(FactionId, new()
                {
                    Id = FactionId,
                    ContentDescriptor = factionDescriptor,
                    Enabled = true,
                    InitialPower = 900,
                    InitialTechLevel = 1,
                    InitialPlayerReputation = -10,
                    FactionType = FactionType.Corp,
                    AllianceType = AllianceId,
                    SpawnMissionChance = 0.1f,
                    GuardCreatureId = "soldier",
                    AgentCreatureId = "warden",
                    CeoMobClassId = string.Empty,
                    MinQmorphosWhenVictims = 0,
                    UseGeneralRewards = true,
                    PortraitsByStrategy = false,
                    ItemDropCategories = new List<string> { FactionId },
                    CanBeCaptured = true,
                    CanBeTraded = true
                });
                existingFaction = Data.Factions.GetRecord(FactionId);
                Debug.Log("[GRK-12] Core faction record inserted.");
            }
            else
            {
                // Heal incomplete records left behind by an interrupted previous stage.
                existingFaction.ContentDescriptor = factionDescriptor;
                existingFaction.Enabled = true;
                existingFaction.InitialPower = 900;
                existingFaction.InitialTechLevel = 1;
                existingFaction.InitialPlayerReputation = -10;
                existingFaction.FactionType = FactionType.Corp;
                existingFaction.AllianceType = AllianceId;
                existingFaction.SpawnMissionChance = 0.1f;
                existingFaction.GuardCreatureId = "soldier";
                existingFaction.AgentCreatureId = "warden";
                existingFaction.CeoMobClassId = string.Empty;
                existingFaction.MinQmorphosWhenVictims = 0;
                existingFaction.UseGeneralRewards = true;
                existingFaction.PortraitsByStrategy = false;
                existingFaction.CanBeCaptured = true;
                existingFaction.CanBeTraded = true;
                if (existingFaction.ItemDropCategories == null)
                    existingFaction.ItemDropCategories = new List<string>();
                if (!existingFaction.ItemDropCategories.Contains(FactionId))
                    existingFaction.ItemDropCategories.Add(FactionId);
                Debug.Log("[GRK-12] Existing faction record repaired and normalized.");
            }

            if (existingFaction == null)
                throw new InvalidOperationException("Faction record insertion returned without a retrievable record.");

            if (Data.Descriptors["factions"].GetDescriptor(FactionId) == null)
                Data.Descriptors["factions"].AddDescriptor(FactionId, factionDescriptor);

            EnsureFactionCoreReady();
            Debug.Log("[GRK-12] Faction core record and descriptor index are synchronized.");
        }

        private static void RegisterFactionPortrait()
        {
            string portraitId = "faction_" + FactionId;
            var existingPortraitRecord = Data.Portraits.GetRecord(portraitId);
            object indexedObject = Data.Descriptors["portraits"].GetDescriptor(portraitId);
            PortraitDescriptor indexedDescriptor = indexedObject as PortraitDescriptor;
            if (indexedObject != null && indexedDescriptor == null)
                throw new InvalidOperationException("Portrait descriptor index '" + portraitId + "' has an unexpected type: " + indexedObject.GetType().FullName);

            PortraitDescriptor portrait = indexedDescriptor;
            if (portrait == null && existingPortraitRecord != null)
                portrait = existingPortraitRecord.ContentDescriptor as PortraitDescriptor;

            if (portrait == null)
            {
                PortraitDescriptor sourcePortrait =
                    Data.Descriptors["portraits"].GetDescriptor("faction_RealWare") as PortraitDescriptor;
                if (sourcePortrait == null)
                    throw new InvalidOperationException("Could not find the vanilla RealWare faction portrait descriptor.");

                portrait = UnityEngine.Object.Instantiate(sourcePortrait);
                if (portrait == null)
                    throw new InvalidOperationException("Could not clone the vanilla RealWare faction portrait descriptor.");
            }

            if (existingPortraitRecord == null)
            {
                Data.Portraits.AddRecord(portraitId, new()
                {
                    Id = portraitId,
                    ContentDescriptor = portrait
                });
            }
            else
            {
                existingPortraitRecord.ContentDescriptor = portrait;
            }

            if (Data.Descriptors["portraits"].GetDescriptor(portraitId) == null)
                Data.Descriptors["portraits"].AddDescriptor(portraitId, portrait);

            EnsureFactionPortraitReady();
            Debug.Log("[GRK-12] Faction portrait record and descriptor index are synchronized.");
        }

        private static void EnsureAllianceCoreReady()
        {
            AllianceRecord record = Data.Alliances.GetRecord(AllianceId);
            AllianceDescriptor descriptor =
                Data.Descriptors["alliances"].GetDescriptor(AllianceId) as AllianceDescriptor;

            if (record == null || record.ContentDescriptor == null || descriptor == null)
                throw new InvalidOperationException("Alliance core is incomplete: record, ContentDescriptor and descriptor index must all exist.");
            if (record.ContentDescriptor != descriptor)
                record.ContentDescriptor = descriptor;
        }

        private static void EnsureFactionPortraitReady()
        {
            string portraitId = "faction_" + FactionId;
            var record = Data.Portraits.GetRecord(portraitId);
            PortraitDescriptor descriptor =
                Data.Descriptors["portraits"].GetDescriptor(portraitId) as PortraitDescriptor;

            if (record == null || record.ContentDescriptor == null || descriptor == null)
                throw new InvalidOperationException("Faction portrait is incomplete: record, ContentDescriptor and descriptor index must all exist.");
            if (record.ContentDescriptor != descriptor)
                record.ContentDescriptor = descriptor;
        }

        private static void EnsureFactionCoreReady()
        {
            FactionRecord record = Data.Factions.GetRecord(FactionId);
            FactionDescriptor descriptor =
                Data.Descriptors["factions"].GetDescriptor(FactionId) as FactionDescriptor;

            if (record == null || record.ContentDescriptor == null || descriptor == null)
                throw new InvalidOperationException("Faction core is incomplete: record, ContentDescriptor and descriptor index must all exist.");
            if (!record.Enabled)
                throw new InvalidOperationException("Faction '" + FactionId + "' is disabled.");
            if (!string.Equals(record.AllianceType, AllianceId, StringComparison.Ordinal))
                throw new InvalidOperationException("Faction alliance link is incorrect: expected '" + AllianceId + "', actual '" + record.AllianceType + "'.");

            if (record.ContentDescriptor != descriptor)
                record.ContentDescriptor = descriptor;

            EnsureAllianceCoreReady();
        }

        private static bool IsAllianceCoreReady()
        {
            try { EnsureAllianceCoreReady(); return true; }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Alliance core validation failed: " + exception.Message);
                return false;
            }
        }

        private static bool IsFactionPortraitReady()
        {
            try { EnsureFactionPortraitReady(); return true; }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Faction portrait validation failed (optional visual metadata): " + exception.Message);
                return false;
            }
        }

        private static bool IsFactionCoreReady()
        {
            try { EnsureFactionCoreReady(); return true; }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Faction core validation failed: " + exception.Message);
                return false;
            }
        }

        private static void SafeDiagnosticMark(string eventName, string details)
        {
            try { DiagnosticReporter.Mark(eventName, details); }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Could not write diagnostic event '" + eventName + "': " + exception.Message);
            }
        }

        private static void RegisterFactionQuestline()
        {
            string questlineId = FactionId + FactionQuestlineRecord.ENDGAME_LOOP_POSTFIX;
            if (Data.FactionQuestlines.GetRecord(questlineId) != null)
            {
                return;
            }

            Data.FactionQuestlines.AddRecord(questlineId, new FactionQuestlineRecord
            {
                Id = questlineId,
                ContentDescriptor = null,
                FactionId = FactionId,
                Strategies = [new(100f, "Expansion")],
                NextStepOnFail = string.Empty
            });
        }

        private static void RegisterMarsStation()
        {
            StationRecord station = Data.Stations.GetRecord(StationId);
            StationRecord surfaceTemplate = Data.Stations.GetRecord("SinkholeOasis");

            if (station == null)
            {
                if (surfaceTemplate == null)
                    throw new InvalidOperationException("Could not find vanilla Mars surface station template 'SinkholeOasis'.");

                var descriptor = UnityEngine.Object.Instantiate(surfaceTemplate.ContentDescriptor);
                if (descriptor == null)
                    throw new InvalidOperationException("Could not clone the vanilla Mars surface station descriptor.");

                Data.Stations.AddRecord(StationId, new StationRecord
                {
                    Id = StationId,
                    ContentDescriptor = descriptor,
                    SpaceObjectId = surfaceTemplate.SpaceObjectId,
                    InitialOwnerFactionId = FactionId,
                    Power = 0,
                    PowerGain = 2,
                    TechLevelGain = 2,
                    UncapturableByDefault = false,
                    CaptureChance = surfaceTemplate.CaptureChance,
                    MissionTemplateId = surfaceTemplate.MissionTemplateId,
                    MissionNameTemplateId = surfaceTemplate.MissionNameTemplateId,
                    BramfaturaId = surfaceTemplate.BramfaturaId,
                    StationType = surfaceTemplate.StationType,
                    SpaceObjectItemDropPercent = surfaceTemplate.SpaceObjectItemDropPercent,
                    InitialPopulation = surfaceTemplate.InitialPopulation,
                    MaxPopulation = surfaceTemplate.MaxPopulation,
                    SpawnOnStart = true
                });
                station = Data.Stations.GetRecord(StationId);
            }
            else if (station.ContentDescriptor == null)
            {
                if (surfaceTemplate == null || surfaceTemplate.ContentDescriptor == null)
                    throw new InvalidOperationException("Existing GRK-12 station has no descriptor and the Sinkhole Oasis template is unavailable.");

                station.ContentDescriptor = UnityEngine.Object.Instantiate(surfaceTemplate.ContentDescriptor);
                if (station.ContentDescriptor == null)
                    throw new InvalidOperationException("Could not repair the GRK-12 station descriptor.");
            }

            if (station == null)
                throw new InvalidOperationException("Station insertion returned without a retrievable record.");

            station.InitialOwnerFactionId = FactionId;
            station.Power = 0;
            station.PowerGain = 2;
            station.TechLevelGain = 2;
            station.UncapturableByDefault = false;
            station.SpawnOnStart = true;
            if (surfaceTemplate != null)
            {
                station.SpaceObjectId = surfaceTemplate.SpaceObjectId;
                station.CaptureChance = surfaceTemplate.CaptureChance;
                station.MissionTemplateId = surfaceTemplate.MissionTemplateId;
                station.MissionNameTemplateId = surfaceTemplate.MissionNameTemplateId;
                station.BramfaturaId = surfaceTemplate.BramfaturaId;
                station.StationType = surfaceTemplate.StationType;
                station.SpaceObjectItemDropPercent = surfaceTemplate.SpaceObjectItemDropPercent;
                station.InitialPopulation = surfaceTemplate.InitialPopulation;
                station.MaxPopulation = surfaceTemplate.MaxPopulation;
            }

            ApplyStationLogoSafely(station.ContentDescriptor, "surface station");

            StationBarterRecord surfaceBarterTemplate = Data.StationBarter.GetRecord("SinkholeOasis");
            StationBarterRecord barter = Data.StationBarter.GetRecord(StationId);
            if (barter == null)
            {
                barter = new StationBarterRecord
                {
                    Id = StationId,
                    ContentDescriptor = null,
                    CorpProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CorpProduceItems),
                    CorpAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CorpAdditionalConsumeItems),
                    CivResProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CivResProduceItems),
                    CivResAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CivResAdditionalConsumeItems),
                    QuasiProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.QuasiProduceItems),
                    QuasiAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.QuasiAdditionalConsumeItems),
                    PiratesProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.PiratesProduceItems),
                    PiratesAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.PiratesAdditionalConsumeItems)
                };
                Data.StationBarter.AddRecord(StationId, barter);
                barter = Data.StationBarter.GetRecord(StationId);
            }

            if (barter == null)
                throw new InvalidOperationException("Station barter insertion returned without a retrievable record.");

            if (barter.CorpProduceItems == null) barter.CorpProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CorpProduceItems);
            if (barter.CorpAdditionalConsumeItems == null) barter.CorpAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CorpAdditionalConsumeItems);
            if (barter.CivResProduceItems == null) barter.CivResProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CivResProduceItems);
            if (barter.CivResAdditionalConsumeItems == null) barter.CivResAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.CivResAdditionalConsumeItems);
            if (barter.QuasiProduceItems == null) barter.QuasiProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.QuasiProduceItems);
            if (barter.QuasiAdditionalConsumeItems == null) barter.QuasiAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.QuasiAdditionalConsumeItems);
            if (barter.PiratesProduceItems == null) barter.PiratesProduceItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.PiratesProduceItems);
            if (barter.PiratesAdditionalConsumeItems == null) barter.PiratesAdditionalConsumeItems = CloneReceiptList(surfaceBarterTemplate == null ? null : surfaceBarterTemplate.PiratesAdditionalConsumeItems);

            AddReceiptOnce(barter.CorpProduceItems, "lab_basic");
            AddReceiptOnce(barter.CorpProduceItems, "device_science");
            AddReceiptOnce(barter.CorpProduceItems, "use_science");
            AddReceiptOnce(barter.CorpProduceItems, "lab_engineer");

            Debug.Log("[GRK-12] Mars surface station and barter record validated. "
                + "Corporate science receipts: lab_basic, device_science, use_science, lab_engineer.");
        }

        private static List<string> CloneReceiptList(List<string> source)
        {
            return source == null ? new List<string>() : new List<string>(source);
        }

        private static void AddReceiptOnce(List<string> receiptIds, string receiptId)
        {
            if (receiptIds == null || string.IsNullOrEmpty(receiptId))
            {
                return;
            }

            foreach (string existingId in receiptIds)
            {
                if (string.Equals(existingId, receiptId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            receiptIds.Add(receiptId);
        }

        private static void RegisterFactionRewards()
        {
            IDictionary factionTables = GetFactionDropTables();

            Dictionary<int, List<ContentDropRecord>> equipment =
                GetOrCreateDropTable(factionTables, FactionId + "_rewardEquipment");

            // Reward tier and points are read from the exact same balance definition
            // used to create the weapon record, preventing tech/price drift.
            AddWeaponReward(equipment, "grk12_pm", 30);
            AddWeaponReward(equipment, "grk12_aps", 25);
            AddWeaponReward(equipment, "grk12_aks74u", 30);
            AddWeaponReward(equipment, "grk12_ak74", 35);
            AddWeaponReward(equipment, "grk12_bizon", 35);
            AddWeaponReward(equipment, "grk12_rpk74", 30);
            AddWeaponReward(equipment, "grk12_asval", 30);
            AddWeaponReward(equipment, "grk12_ks23", 25);
            AddWeaponReward(equipment, "grk12_pkm", 25);
            AddWeaponReward(equipment, "grk12_svd", 22);
            AddWeaponReward(equipment, "grk12_vss", 20);
            AddWeaponReward(equipment, "grk12_groza", 25);
            AddWeaponReward(equipment, "grk12_rpg6", 12);

            // The old consumables table contained vodka only. Populate the starter pool.
            Dictionary<int, List<ContentDropRecord>> consumables =
                GetOrCreateDropTable(factionTables, FactionId + "_rewardConsumables");
            AddDropReward(consumables, 1, "vodka_bottle_1", 20, 50);
            AddDropReward(consumables, 1, "small_basic_ammo", 20, 48);
            AddDropReward(consumables, 1, "rifle_basic_ammo", 20, 45);
            AddDropReward(consumables, 1, "shotgun_shrapnel_ammo", 20, 75);
            AddDropReward(consumables, 1, "medical_kit_1", 30, 50);
            AddDropReward(consumables, 1, "military_parts_container", 20, 150);
            AddDropReward(consumables, 3, "frag_grenade", 35, 100);
            AddDropReward(consumables, 4, "smoke_grenade", 40, 144);

            // Chips are a separate reward category; make its early tiers usable.
            Dictionary<int, List<ContentDropRecord>> chips =
                GetOrCreateDropTable(factionTables, FactionId + "_rewardChips");
            AddDropReward(chips, 1, "low_chip", 15, 180);
            AddDropReward(chips, 2, "mercenary_chip", 15, 270);
            AddDropReward(chips, 3, "class_chip", 15, 210);
            AddDropReward(chips, 5, "medium_chip", 35, 270);
            // Vanilla corporations expose a faction-specific company tech chip at level 10.
            AddDropReward(chips, 10, TechnologyRegistrar.CompanyChipId, 95, 650);

            Debug.Log("[GRK-12] Reward tables ready: equipment=" + CountDropRecords(equipment)
                + ", consumables=" + CountDropRecords(consumables)
                + ", chips=" + CountDropRecords(chips) + ".");
        }

        private static Dictionary<int, List<ContentDropRecord>> GetOrCreateDropTable(IDictionary factionTables, string key)
        {
            Dictionary<int, List<ContentDropRecord>> existing = factionTables.Contains(key)
                ? factionTables[key] as Dictionary<int, List<ContentDropRecord>>
                : null;
            if (existing != null) return existing;

            Dictionary<int, List<ContentDropRecord>> created = CreateEmptyTenTierDropTable();
            factionTables[key] = created;
            return created;
        }

        private static int CountDropRecords(Dictionary<int, List<ContentDropRecord>> table)
        {
            int count = 0;
            foreach (List<ContentDropRecord> tier in table.Values)
            {
                if (tier != null) count += tier.Count;
            }
            return count;
        }

        private static void AddWeaponReward(Dictionary<int, List<ContentDropRecord>> table,
            string weaponId, int weight)
        {
            int techLevel;
            int price;
            if (!WeaponRegistrar.TryGetWeaponEconomy(weaponId, out techLevel, out price))
            {
                Debug.LogWarning("[GRK-12] No balance definition exists for faction weapon reward '" + weaponId + "'.");
                return;
            }

            AddDropReward(table, techLevel, weaponId, weight, price);
        }

        private static void AddDropReward(Dictionary<int, List<ContentDropRecord>> table, int tier,
            string itemId, int weight, int points)
        {
            if (table == null) return;
            if (WeaponRegistrar.FindItem(itemId) == null)
            {
                Debug.LogWarning("[GRK-12] Skipping reward '" + itemId
                    + "' at tech level " + tier + " because its item record is not registered.");
                return;
            }

            if (!table.ContainsKey(tier)) table[tier] = new List<ContentDropRecord>();
            foreach (ContentDropRecord existing in table[tier])
            {
                if (existing == null || existing.ContentIds == null) continue;
                foreach (string existingId in existing.ContentIds)
                {
                    if (string.Equals(existingId, itemId, StringComparison.OrdinalIgnoreCase)) return;
                }
            }

            table[tier].Add(new ContentDropRecord
            {
                TechLevel = tier,
                ContentIds = new List<string> { itemId },
                Weight = weight,
                Points = points
            });
        }

        private static IDictionary GetFactionDropTables()
        {
            object registry = Data.FactionDrop;
            if (registry == null)
            {
                throw new InvalidOperationException("The game's faction reward registry is not initialized.");
            }

            FieldInfo field = FindFieldInHierarchy(registry.GetType(), "_recordsByFactions");
            IDictionary tables = field == null ? null : field.GetValue(registry) as IDictionary;
            if (tables == null)
            {
                throw new InvalidOperationException("Could not access the game's faction reward table. The 1.0.3 internal field '_recordsByFactions' was not found or was not a dictionary.");
            }
            return tables;
        }

        private static FieldInfo FindFieldInHierarchy(Type type, string fieldName)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName, PrivateInstance | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    return field;
                }
                type = type.BaseType;
            }
            return null;
        }

        private static void LoadStationLogo(string modContentPath)
        {
            if (_stationLogoSprite != null || _stationLogoLoadAttempted)
            {
                return;
            }
            _stationLogoLoadAttempted = true;

            string logoPath = string.IsNullOrEmpty(modContentPath)
                ? null
                : Path.Combine(modContentPath, "content", "Stations", StationLogoFileName);

            if (string.IsNullOrEmpty(logoPath) || !File.Exists(logoPath))
            {
                Debug.LogWarning("[GRK-12] Station emblem was not found: " + logoPath
                    + ". The station will retain its cloned vanilla icon.");
                return;
            }

            Texture2D texture = null;
            try
            {
                byte[] imageBytes = File.ReadAllBytes(logoPath);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, imageBytes))
                {
                    UnityEngine.Object.Destroy(texture);
                    Debug.LogError("[GRK-12] Could not decode station emblem: " + logoPath);
                    return;
                }

                texture.name = "grk12_station_emblem_texture";
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 1;

                Sprite sprite = Sprite.Create(texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    Math.Max(1f, texture.width * 2f));

                if (sprite == null)
                {
                    UnityEngine.Object.Destroy(texture);
                    Debug.LogError("[GRK-12] Unity could not create the station emblem sprite.");
                    return;
                }

                sprite.name = "grk12_station_emblem";
                _stationLogoTexture = texture;
                _stationLogoSprite = sprite;
                Debug.Log("[GRK-12] Loaded GRK-12 station emblem: " + logoPath
                    + " (" + texture.width + "x" + texture.height + ").");
            }
            catch (Exception exception)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                Debug.LogError("[GRK-12] Failed to load station emblem: " + exception);
            }
        }

        private static void ApplyStationLogoToDescriptor(object descriptor, string descriptorRole)
        {
            if (descriptor == null)
            {
                Debug.LogWarning("[GRK-12] Cannot apply station emblem: " + descriptorRole + " descriptor is null.");
                return;
            }
            if (_stationLogoSprite == null || _stationLogoTexture == null)
            {
                Debug.LogWarning("[GRK-12] Station emblem is unavailable; " + descriptorRole
                    + " descriptor keeps its cloned vanilla visual.");
                return;
            }

            int replaced = 0;
            List<string> candidates = new List<string>();
            for (Type current = descriptor.GetType(); current != null; current = current.BaseType)
            {
                FieldInfo[] fields = current.GetFields(PrivateInstance | BindingFlags.DeclaredOnly);
                foreach (FieldInfo field in fields)
                {
                    if (field.IsStatic) continue;
                    bool acceptsSprite = field.FieldType.IsAssignableFrom(typeof(Sprite));
                    bool acceptsTexture = field.FieldType.IsAssignableFrom(typeof(Texture2D));
                    if (!acceptsSprite && !acceptsTexture) continue;

                    candidates.Add(field.Name + ":" + field.FieldType.Name);
                    if (!IsStationLogoMember(field.Name) || field.IsInitOnly) continue;

                    try
                    {
                        field.SetValue(descriptor, acceptsSprite ? (object)_stationLogoSprite : _stationLogoTexture);
                        replaced++;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning("[GRK-12] Could not set " + descriptorRole + " visual field '"
                            + field.Name + "': " + exception.Message);
                    }
                }

                PropertyInfo[] properties = current.GetProperties(PrivateInstance | BindingFlags.DeclaredOnly);
                foreach (PropertyInfo property in properties)
                {
                    if (!property.CanWrite || property.GetIndexParameters().Length != 0) continue;
                    bool acceptsSprite = property.PropertyType.IsAssignableFrom(typeof(Sprite));
                    bool acceptsTexture = property.PropertyType.IsAssignableFrom(typeof(Texture2D));
                    if (!acceptsSprite && !acceptsTexture) continue;

                    candidates.Add(property.Name + ":" + property.PropertyType.Name);
                    if (!IsStationLogoMember(property.Name)) continue;

                    try
                    {
                        property.SetValue(descriptor,
                            acceptsSprite ? (object)_stationLogoSprite : _stationLogoTexture, null);
                        replaced++;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogWarning("[GRK-12] Could not set " + descriptorRole + " visual property '"
                            + property.Name + "': " + exception.Message);
                    }
                }
            }

            if (replaced == 0)
            {
                Debug.LogWarning("[GRK-12] No writable icon/portrait/logo member was found on "
                    + descriptorRole + " descriptor type " + descriptor.GetType().FullName
                    + ". Sprite/texture members: " + string.Join(", ", candidates.ToArray()));
            }
            else
            {
                Debug.Log("[GRK-12] Applied GRK-12 emblem to " + replaced + " visual member(s) on "
                    + descriptorRole + " descriptor " + descriptor.GetType().Name + ".");
            }
        }

        private static bool IsStationLogoMember(string memberName)
        {
            string normalized = memberName.ToLowerInvariant();
            return normalized.Contains("icon")
                || normalized.Contains("portrait")
                || normalized.Contains("logo")
                || normalized.Contains("emblem")
                || normalized.Contains("sprite");
        }

        private static Dictionary<int, List<ContentDropRecord>> CreateEmptyTenTierDropTable()
        {
            var table = new Dictionary<int, List<ContentDropRecord>>();
            for (int tier = 0; tier <= 10; tier++)
            {
                table[tier] = new List<ContentDropRecord>();
            }
            return table;
        }

        private static void RegisterUnitDrops()
        {
            // A small placeholder patrol uses a vanilla soldier mob class.
            // It makes GRK-12 a real faction participant before custom Soviet
            // unit visuals and creature records are authored.
            object registry = Data.LocationUnitDrop;
            if (registry == null)
            {
                throw new InvalidOperationException("The game's location unit-drop registry is not initialized.");
            }

            FieldInfo field = FindFieldInHierarchy(registry.GetType(), "_recordsByLocations");
            IDictionary locations = field == null ? null : field.GetValue(registry) as IDictionary;
            if (locations == null)
            {
                throw new InvalidOperationException("Could not access the game's location unit-drop table. The 1.0.3 internal field '_recordsByLocations' was not found or was not a dictionary.");
            }

            foreach (DictionaryEntry location in locations)
            {
                IList locationDrops = location.Value as IList;
                if (locationDrops == null)
                {
                    continue;
                }

                bool alreadyPresent = false;
                foreach (object value in locationDrops)
                {
                    UnitDropRecord existing = value as UnitDropRecord;
                    if (existing != null && existing.AllowedFactions != null && existing.AllowedFactions.Contains(FactionId))
                    {
                        alreadyPresent = true;
                        break;
                    }
                }
                if (alreadyPresent)
                {
                    continue;
                }

                locationDrops.Add(new UnitDropRecord
                {
                    TechLevel = 1,
                    UnitSize = new(2, 2),
                    LeaderSpawn = [],
                    MobClasses = [new(1f, "soldier")],
                    AllowedFactions = [FactionId],
                    Weight = 5,
                    Points = 70
                });
            }
        }
    }
}
