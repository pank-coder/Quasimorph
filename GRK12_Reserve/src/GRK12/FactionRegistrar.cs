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
            // Questline data is part of the faction's runtime identity on some game builds.
            // Install it alongside the faction record, before the runtime faction model is created.
            RunRegistrationStage("early faction questline", RegisterFactionQuestline);

            Debug.Log("[GRK-12] Faction core, alliance and questline registered before runtime bootstrap.");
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
                // Clone the live vanilla record so fields added by the installed game
                // version are retained. Only replace values that identify this alliance.
                AllianceRecord sourceRecord = Data.Alliances.GetRecord("Corporation");
                AllianceRecord clone = ShallowCloneRecord(sourceRecord) as AllianceRecord;
                if (clone == null)
                    throw new InvalidOperationException("Could not clone the vanilla Corporation alliance record.");

                clone.Id = AllianceId;
                clone.ContentDescriptor = descriptor;
                clone.AllowStrife = false;
                clone.DefaultFactionType = FactionType.Corp;
                clone.TradeFactionLists = new List<string> { FactionId };
                Data.Alliances.AddRecord(AllianceId, clone);
                existingRecord = Data.Alliances.GetRecord(AllianceId);
            }
            else
            {
                existingRecord.ContentDescriptor = descriptor;
                existingRecord.AllowStrife = false;
                existingRecord.DefaultFactionType = FactionType.Corp;
                existingRecord.TradeFactionLists = new List<string>(
                    existingRecord.TradeFactionLists ?? new List<string>());
                if (!existingRecord.TradeFactionLists.Contains(FactionId))
                    existingRecord.TradeFactionLists.Add(FactionId);
            }

            if (existingRecord == null)
                throw new InvalidOperationException("Alliance insertion returned without a retrievable record.");

            object finalDescriptor = Data.Descriptors["alliances"].GetDescriptor(AllianceId);
            if (finalDescriptor == null)
                Data.Descriptors["alliances"].AddDescriptor(AllianceId, descriptor);
            else if (!object.ReferenceEquals(finalDescriptor, descriptor))
                existingRecord.ContentDescriptor = finalDescriptor as AllianceDescriptor ?? descriptor;

            EnsureAllianceCoreReady();
        }

        private static void RegisterFaction()
        {
            FactionRecord existingFaction = Data.Factions.GetRecord(FactionId);
            object indexedObject = Data.Descriptors["factions"].GetDescriptor(FactionId);
            FactionDescriptor indexedDescriptor = indexedObject as FactionDescriptor;
            if (indexedObject != null && indexedDescriptor == null)
                throw new InvalidOperationException("Faction descriptor index '" + FactionId + "' has an unexpected type: " + indexedObject.GetType().FullName);

            FactionDescriptor factionDescriptor = indexedDescriptor;
            if (factionDescriptor == null && existingFaction != null)
                factionDescriptor = existingFaction.ContentDescriptor as FactionDescriptor;

            if (factionDescriptor == null)
            {
                FactionDescriptor sourceDescriptor =
                    Data.Descriptors["factions"].GetDescriptor("RealWare") as FactionDescriptor;
                if (sourceDescriptor == null)
                    throw new InvalidOperationException("Could not find the vanilla RealWare faction descriptor.");

                factionDescriptor = UnityEngine.Object.Instantiate(sourceDescriptor);
                if (factionDescriptor == null)
                    throw new InvalidOperationException("Could not clone the vanilla RealWare faction descriptor.");
            }

            if (existingFaction == null)
            {
                // Do not construct a partial FactionRecord with a hard-coded list of
                // fields. Clone RealWare so any required 1.0.4 fields survive, then
                // replace the values that are specific to GRK-12.
                FactionRecord sourceRecord = Data.Factions.GetRecord("RealWare");
                existingFaction = ShallowCloneRecord(sourceRecord) as FactionRecord;
                if (existingFaction == null)
                    throw new InvalidOperationException("Could not clone the vanilla RealWare faction record.");

                existingFaction.Id = FactionId;
                ConfigureFactionRecord(existingFaction, factionDescriptor);
                Data.Factions.AddRecord(FactionId, existingFaction);
                existingFaction = Data.Factions.GetRecord(FactionId);
                Debug.Log("[GRK-12] Faction record cloned from the 1.0.4 RealWare template and inserted.");
            }
            else
            {
                ConfigureFactionRecord(existingFaction, factionDescriptor);
                Debug.Log("[GRK-12] Existing faction record repaired and normalized.");
            }

            if (existingFaction == null)
                throw new InvalidOperationException("Faction insertion returned without a retrievable record.");

            object finalDescriptor = Data.Descriptors["factions"].GetDescriptor(FactionId);
            if (finalDescriptor == null)
                Data.Descriptors["factions"].AddDescriptor(FactionId, factionDescriptor);
            else if (!object.ReferenceEquals(finalDescriptor, existingFaction.ContentDescriptor))
                existingFaction.ContentDescriptor = finalDescriptor as FactionDescriptor ?? factionDescriptor;

            EnsureFactionCoreReady();
            Debug.Log("[GRK-12] Faction record and descriptor index are synchronized.");
        }

        private static void ConfigureFactionRecord(FactionRecord record, FactionDescriptor descriptor)
        {
            if (record == null) throw new ArgumentNullException("record");
            record.ContentDescriptor = descriptor;
            record.Enabled = true;
            record.InitialPower = 900;
            record.InitialTechLevel = 1;
            record.InitialPlayerReputation = -10;
            record.FactionType = FactionType.Corp;
            record.AllianceType = AllianceId;
            record.SpawnMissionChance = 0.1f;
            record.GuardCreatureId = "soldier";
            record.AgentCreatureId = "warden";
            record.CeoMobClassId = string.Empty;
            record.MinQmorphosWhenVictims = 0;
            record.UseGeneralRewards = true;
            record.PortraitsByStrategy = false;
            record.CanBeCaptured = true;
            record.CanBeTraded = true;

            // Faction records in the 1.0.4 base data include this corporate
            // reinforcement field. The RealWare clone supplies the known-valid
            // value; set it explicitly when the member is writable.
            if (!TrySetMemberValue(record, "CEOGuardCreatureId", "rwa_elite"))
            {
                object inheritedValue = GetMemberValue(record, "CEOGuardCreatureId");
                if (inheritedValue == null || string.IsNullOrEmpty(inheritedValue.ToString()))
                    Debug.LogWarning("[GRK-12] CEOGuardCreatureId could not be assigned; retaining the donor record value.");
            }

            record.ItemDropCategories = new List<string> { FactionId };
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
            StationRecord surfaceTemplate = Data.Stations.GetRecord("SinkholeOasis");
            if (surfaceTemplate == null)
                throw new InvalidOperationException("Could not find vanilla Mars surface station template 'SinkholeOasis'.");

            StationRecord station = Data.Stations.GetRecord(StationId);
            object descriptorTable = null;
            string descriptorTableName = null;

            // Prefer the descriptor index when it already has the GRK-12 key;
            // keep the record pointed at the same object the game resolves by ID.
            string descriptorSourceId = "SinkholeOasis";
            UnityEngine.Object stationDescriptor =
                FindDescriptorInRegistry(StationId, out descriptorTable, out descriptorTableName);

            if (stationDescriptor == null && station != null)
                stationDescriptor = station.ContentDescriptor as UnityEngine.Object;

            if (stationDescriptor == null)
            {
                UnityEngine.Object templateDescriptor = surfaceTemplate.ContentDescriptor as UnityEngine.Object;
                if (templateDescriptor == null)
                    templateDescriptor = FindDescriptorInRegistry("SinkholeOasis", out descriptorTable, out descriptorTableName);

                // Some 1.0.4 station records do not carry a ContentDescriptor and
                // SinkholeOasis may not have a registered station descriptor at all.
                // Paragon is a known-good visual donor in the current game data;
                // only its visual is borrowed, while the GRK-12 station stays on Mars.
                if (templateDescriptor == null)
                {
                    descriptorSourceId = "Paragon";
                    StationRecord visualDonor = Data.Stations.GetRecord(descriptorSourceId);
                    if (visualDonor != null)
                        templateDescriptor = visualDonor.ContentDescriptor as UnityEngine.Object;
                    if (templateDescriptor == null)
                        templateDescriptor = FindDescriptorInRegistry(descriptorSourceId, out descriptorTable, out descriptorTableName);

                    if (templateDescriptor != null)
                        Debug.Log("[GRK-12] SinkholeOasis has no station descriptor; using the Paragon visual as a fallback donor.");
                }

                if (templateDescriptor == null)
                    throw new InvalidOperationException(
                        "Neither SinkholeOasis nor Paragon exposes a usable station ContentDescriptor/descriptor entry.");

                stationDescriptor = UnityEngine.Object.Instantiate(templateDescriptor);
                if (stationDescriptor == null)
                    throw new InvalidOperationException("Could not clone the station descriptor from '" + descriptorSourceId + "'.");
            }

            if (station == null)
            {
                station = new StationRecord
                {
                    Id = StationId,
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
                };

                if (!TrySetMemberValue(station, "ContentDescriptor", stationDescriptor))
                    throw new InvalidOperationException("Could not assign the cloned station ContentDescriptor.");

                Data.Stations.AddRecord(StationId, station);
                station = Data.Stations.GetRecord(StationId);
            }
            else
            {
                if (!TrySetMemberValue(station, "ContentDescriptor", stationDescriptor))
                    throw new InvalidOperationException("Could not repair the station ContentDescriptor.");
            }

            if (station == null)
                throw new InvalidOperationException("Station insertion returned without a retrievable record.");

            if (station.ContentDescriptor == null)
                throw new InvalidOperationException("GRK-12 station ContentDescriptor is still null after registration.");

            // Index the cloned station descriptor beside the source descriptor.
            // Some builds resolve station visuals through this table, not the record.
            if (descriptorTable == null || descriptorTableName == null)
            {
                UnityEngine.Object ignored = FindDescriptorInRegistry(descriptorSourceId, out descriptorTable, out descriptorTableName);
            }
            if (descriptorTable != null)
                EnsureDescriptorIndexed(descriptorTable, StationId, station.ContentDescriptor as UnityEngine.Object);
            else
                Debug.LogWarning("[GRK-12] Station descriptor was assigned to the record, but its descriptor table could not be identified.");

            station.InitialOwnerFactionId = FactionId;
            station.Power = 0;
            station.PowerGain = 2;
            station.TechLevelGain = 2;
            station.UncapturableByDefault = false;
            station.SpawnOnStart = true;
            station.SpaceObjectId = surfaceTemplate.SpaceObjectId;
            station.CaptureChance = surfaceTemplate.CaptureChance;
            station.MissionTemplateId = surfaceTemplate.MissionTemplateId;
            station.MissionNameTemplateId = surfaceTemplate.MissionNameTemplateId;
            station.BramfaturaId = surfaceTemplate.BramfaturaId;
            station.StationType = surfaceTemplate.StationType;
            station.SpaceObjectItemDropPercent = surfaceTemplate.SpaceObjectItemDropPercent;
            station.InitialPopulation = surfaceTemplate.InitialPopulation;
            station.MaxPopulation = surfaceTemplate.MaxPopulation;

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
                + "Descriptor table: " + (descriptorTableName ?? "<record-only>") + ".");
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

        private static object ShallowCloneRecord(object source)
        {
            if (source == null) return null;
            MethodInfo clone = typeof(object).GetMethod("MemberwiseClone",
                BindingFlags.Instance | BindingFlags.NonPublic);
            return clone == null ? null : clone.Invoke(source, null);
        }

        private static object GetMemberValue(object target, string memberName)
        {
            if (target == null) return null;
            for (Type current = target.GetType(); current != null; current = current.BaseType)
            {
                PropertyInfo property = current.GetProperty(memberName,
                    PrivateInstance | BindingFlags.IgnoreCase | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0)
                {
                    try { return property.GetValue(target, null); } catch { }
                }

                FieldInfo field = current.GetField(memberName,
                    PrivateInstance | BindingFlags.IgnoreCase | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    try { return field.GetValue(target); } catch { }
                }
            }
            return null;
        }

        private static bool TrySetMemberValue(object target, string memberName, object value)
        {
            if (target == null) return false;
            for (Type current = target.GetType(); current != null; current = current.BaseType)
            {
                PropertyInfo property = current.GetProperty(memberName,
                    PrivateInstance | BindingFlags.IgnoreCase | BindingFlags.DeclaredOnly);
                if (property != null && property.CanWrite && property.GetIndexParameters().Length == 0)
                {
                    try
                    {
                        Type destinationType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                        if (value == null || destinationType.IsInstanceOfType(value))
                        {
                            property.SetValue(target, value, null);
                            return true;
                        }
                    }
                    catch { }
                }

                FieldInfo field = current.GetField(memberName,
                    PrivateInstance | BindingFlags.IgnoreCase | BindingFlags.DeclaredOnly);
                if (field != null && !field.IsInitOnly)
                {
                    try
                    {
                        Type destinationType = Nullable.GetUnderlyingType(field.FieldType) ?? field.FieldType;
                        if (value == null || destinationType.IsInstanceOfType(value))
                        {
                            field.SetValue(target, value);
                            return true;
                        }
                    }
                    catch { }
                }
            }
            return false;
        }

        private static UnityEngine.Object FindDescriptorInRegistry(
            string descriptorId, out object descriptorTable, out string descriptorTableName)
        {
            descriptorTable = null;
            descriptorTableName = null;
            if (Data.Descriptors == null) return null;

            IDictionary tables = Data.Descriptors as IDictionary;
            if (tables != null)
            {
                foreach (DictionaryEntry entry in tables)
                {
                    UnityEngine.Object descriptor = GetDescriptorFromTable(entry.Value, descriptorId);
                    if (descriptor != null)
                    {
                        descriptorTable = entry.Value;
                        descriptorTableName = entry.Key == null ? "<unknown>" : entry.Key.ToString();
                        return descriptor;
                    }
                }
            }

            // Fallback for builds where the descriptor registry is not exposed as
            // a non-generic IDictionary.
            string[] likelyTables = { "stations", "station", "surfacestations", "surfaceStations" };
            foreach (string tableName in likelyTables)
            {
                try
                {
                    object table = Data.Descriptors[tableName];
                    UnityEngine.Object descriptor = GetDescriptorFromTable(table, descriptorId);
                    if (descriptor != null)
                    {
                        descriptorTable = table;
                        descriptorTableName = tableName;
                        return descriptor;
                    }
                }
                catch { }
            }
            return null;
        }

        private static UnityEngine.Object GetDescriptorFromTable(object table, string descriptorId)
        {
            if (table == null) return null;
            MethodInfo[] methods = table.GetType().GetMethods(PrivateInstance);
            foreach (MethodInfo method in methods)
            {
                if (!string.Equals(method.Name, "GetDescriptor", StringComparison.OrdinalIgnoreCase)) continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != 1 || parameters[0].ParameterType != typeof(string)) continue;
                try
                {
                    return method.Invoke(table, new object[] { descriptorId }) as UnityEngine.Object;
                }
                catch { }
            }
            return null;
        }

        private static void EnsureDescriptorIndexed(object table, string descriptorId, UnityEngine.Object descriptor)
        {
            if (table == null || descriptor == null) return;
            UnityEngine.Object current = GetDescriptorFromTable(table, descriptorId);
            if (current != null)
            {
                if (current != descriptor)
                    Debug.LogWarning("[GRK-12] Station descriptor index already contains another object for '" + descriptorId + "'.");
                return;
            }

            MethodInfo[] methods = table.GetType().GetMethods(PrivateInstance);
            foreach (MethodInfo method in methods)
            {
                if (!string.Equals(method.Name, "AddDescriptor", StringComparison.OrdinalIgnoreCase)) continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length != 2 || parameters[0].ParameterType != typeof(string)) continue;
                if (!parameters[1].ParameterType.IsInstanceOfType(descriptor)) continue;

                try
                {
                    method.Invoke(table, new object[] { descriptorId, descriptor });
                    Debug.Log("[GRK-12] Indexed station descriptor '" + descriptorId + "'.");
                    return;
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException("Could not index station descriptor '" + descriptorId + "'.", exception);
                }
            }

            Debug.LogWarning("[GRK-12] Descriptor table has no compatible AddDescriptor method for '" + descriptorId + "'.");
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
