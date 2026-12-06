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

        private static bool _registered;
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string StationLogoFileName = "grk12_station_emblem.png";

        private static Texture2D _stationLogoTexture;
        private static Sprite _stationLogoSprite;
        private static bool _stationLogoLoadAttempted;

        internal static void RegisterFactionCoreEarly()
        {
            // Register the alliance first: a faction pointing to an absent alliance
            // can be discarded or omitted when the game builds its runtime faction state.
            // Item-dependent content remains deferred until AfterBootstrap.
            RegisterAlliance();

            // A fixed portrait is part of the faction's initialization contract:
            // PortraitsByStrategy is false, so the runtime expects faction_<id>
            // to exist when it builds the faction state.
            RunRegistrationStage("early faction portrait", RegisterFactionPortrait);
            RegisterFaction();

            bool factionExists = Data.Factions.GetRecord(FactionId) != null;
            bool allianceExists = Data.Alliances.GetRecord(AllianceId) != null;
            bool factionDescriptorExists =
                Data.Descriptors["factions"].GetDescriptor(FactionId) != null;
            bool allianceDescriptorExists =
                Data.Descriptors["alliances"].GetDescriptor(AllianceId) != null;
            bool portraitExists = false;
            bool portraitDescriptorExists = false;
            try
            {
                portraitExists = Data.Portraits.GetRecord("faction_" + FactionId) != null;
                portraitDescriptorExists =
                    Data.Descriptors["portraits"].GetDescriptor("faction_" + FactionId) != null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Could not verify the early faction portrait registry: " + exception);
            }

            DiagnosticReporter.Mark("EarlyFactionCoreRegistration",
                "phase=AfterConfigsLoaded; factionExists=" + factionExists
                + "; factionDescriptorExists=" + factionDescriptorExists
                + "; allianceExists=" + allianceExists
                + "; allianceDescriptorExists=" + allianceDescriptorExists
                + "; portraitExists=" + portraitExists
                + "; portraitDescriptorExists=" + portraitDescriptorExists + ".");

            if (!factionExists || !allianceExists
                || !factionDescriptorExists || !allianceDescriptorExists)
            {
                throw new InvalidOperationException(
                    "GRK-12 faction core or alliance descriptor is incomplete during AfterConfigsLoaded. "
                    + "The full registration will be retried after bootstrap.");
            }

            if (!portraitExists || !portraitDescriptorExists)
            {
                Debug.LogWarning("[GRK-12] The faction core exists, but its fixed portrait is not indexed before bootstrap.");
            }
        }

        internal static void RegisterFactionAndMarsStation(string modContentPath)
        {
            if (_registered)
            {
                Debug.Log("[GRK-12] Faction/station registration already ran in this session.");
                return;
            }

            RunRegistrationStage("station logo load", delegate { LoadStationLogo(modContentPath); });
            RunRegistrationStage("alliance", RegisterAlliance);

            bool allianceReady = Data.Alliances.GetRecord(AllianceId) != null
                && Data.Descriptors["alliances"].GetDescriptor(AllianceId) != null;
            if (!allianceReady)
            {
                Debug.LogError("[GRK-12] Alliance record/descriptor is still missing. "
                    + "Faction, station, reward and unit-drop stages will be skipped.");
                DiagnosticReporter.Mark("FactionRegistration", "FAILED: alliance record or descriptor missing.");
                return;
            }

            // Retry the fixed portrait before touching the faction record. This also
            // repairs an early portrait registration that ran before its registry was ready.
            RunRegistrationStage("faction portrait", RegisterFactionPortrait);
            RunRegistrationStage("faction", RegisterFaction);

            bool factionExists = Data.Factions.GetRecord(FactionId) != null
                && Data.Descriptors["factions"].GetDescriptor(FactionId) != null;
            if (!factionExists)
            {
                Debug.LogError("[GRK-12] Faction record or descriptor is still missing after its registration stage. "
                    + "Station, reward and unit-drop stages will be skipped.");
                DiagnosticReporter.Mark("FactionRegistration", "FAILED: faction record or descriptor missing.");
                return;
            }

            RunRegistrationStage("faction/station emblem", ApplyFactionLogos);
            RunRegistrationStage("faction questline", RegisterFactionQuestline);

            // Station setup is optional relative to faction identity. A bad surface
            // template or barter record must never prevent the faction itself from
            // being registered and displayed.
            RunRegistrationStage("Mars surface station", RegisterMarsStation);
            RunRegistrationStage("faction rewards", RegisterFactionRewards);
            RunRegistrationStage("unit drops", RegisterUnitDrops);

            _registered = true;
            DiagnosticReporter.Mark("FactionRegistration", "SUCCESS: faction record exists; station/reward stages were isolated.");
            Debug.Log("[GRK-12] Faction registration completed. Faction exists: "
                + (Data.Factions.GetRecord(FactionId) != null)
                + "; station exists: " + (Data.Stations.GetRecord(StationId) != null) + ".");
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
                DiagnosticReporter.Mark("RegistrationStageFailed", stageName + " | " + exception.GetType().Name + ": " + exception.Message);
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
            if (existingRecord != null)
            {
                if (Data.Descriptors["alliances"].GetDescriptor(AllianceId) == null)
                {
                    AllianceDescriptor existingDescriptor = existingRecord.ContentDescriptor as AllianceDescriptor;
                    if (existingDescriptor != null)
                    {
                        Data.Descriptors["alliances"].AddDescriptor(AllianceId, existingDescriptor);
                    }
                }
                return;
            }

            AllianceDescriptor sourceDescriptor = Data.Descriptors["alliances"].GetDescriptor("Corporation") as AllianceDescriptor;
            if (sourceDescriptor == null)
            {
                throw new InvalidOperationException("Could not find the vanilla Corporation alliance descriptor.");
            }

            AllianceDescriptor descriptor = UnityEngine.Object.Instantiate(sourceDescriptor);
            Data.Alliances.AddRecord(AllianceId, new()
            {
                Id = AllianceId,
                ContentDescriptor = descriptor,
                AllowStrife = false,
                DefaultFactionType = FactionType.Corp,
                TradeFactionLists = [FactionId]
            });

            if (Data.Descriptors["alliances"].GetDescriptor(AllianceId) == null)
            {
                Data.Descriptors["alliances"].AddDescriptor(AllianceId, descriptor);
            }
        }

        private static void RegisterFaction()
        {
            // The faction core must not depend on Data.Portraits: that registry may
            // not be ready during AfterConfigsLoaded, while the faction itself must
            // already exist before runtime faction initialization.
            FactionRecord existingFaction = Data.Factions.GetRecord(FactionId);
            FactionDescriptor factionDescriptor = existingFaction == null
                ? null
                : existingFaction.ContentDescriptor as FactionDescriptor;

            if (factionDescriptor == null)
            {
                FactionDescriptor sourceFactionDescriptor =
                    Data.Descriptors["factions"].GetDescriptor("RealWare") as FactionDescriptor;
                if (sourceFactionDescriptor == null)
                {
                    throw new InvalidOperationException("Could not find the vanilla RealWare faction descriptor.");
                }

                factionDescriptor = UnityEngine.Object.Instantiate(sourceFactionDescriptor);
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
                Debug.Log("[GRK-12] Core faction record inserted.");
            }
            else
            {
                Debug.Log("[GRK-12] Core faction record already exists.");
            }

            try
            {
                if (Data.Descriptors["factions"].GetDescriptor(FactionId) == null)
                {
                    Data.Descriptors["factions"].AddDescriptor(FactionId, factionDescriptor);
                }
                Debug.Log("[GRK-12] Faction descriptor index is ready.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Faction record exists, but descriptor indexing failed: " + exception);
                throw;
            }

            Debug.Log("[GRK-12] Faction core registration finished. Exists="
                + (Data.Factions.GetRecord(FactionId) != null)
                + "; descriptor=" + (Data.Descriptors["factions"].GetDescriptor(FactionId) != null) + ".");
        }

        private static void RegisterFactionPortrait()
        {
            string portraitId = "faction_" + FactionId;
            var existingPortraitRecord = Data.Portraits.GetRecord(portraitId);
            PortraitDescriptor portrait = existingPortraitRecord == null
                ? null
                : existingPortraitRecord.ContentDescriptor as PortraitDescriptor;

            if (portrait == null)
            {
                PortraitDescriptor sourcePortrait =
                    Data.Descriptors["portraits"].GetDescriptor("faction_RealWare") as PortraitDescriptor;
                if (sourcePortrait == null)
                {
                    throw new InvalidOperationException("Could not find the vanilla RealWare faction portrait descriptor.");
                }

                portrait = UnityEngine.Object.Instantiate(sourcePortrait);
            }

            if (existingPortraitRecord == null)
            {
                Data.Portraits.AddRecord(portraitId, new()
                {
                    Id = portraitId,
                    ContentDescriptor = portrait
                });
            }

            if (Data.Descriptors["portraits"].GetDescriptor(portraitId) == null)
            {
                Data.Descriptors["portraits"].AddDescriptor(portraitId, portrait);
            }

            Debug.Log("[GRK-12] Faction portrait record and descriptor registered.");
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
            if (Data.Stations.GetRecord(StationId) != null)
            {
                return;
            }

            // Use the real Mars surface military outpost as the template.
            // Sinkhole Oasis is a ground station, unlike the orbital Shu Center.
            StationRecord surfaceTemplate = Data.Stations.GetRecord("SinkholeOasis");
            if (surfaceTemplate == null)
            {
                throw new InvalidOperationException("Could not find vanilla Mars surface station template 'SinkholeOasis'.");
            }

            var stationDescriptor = UnityEngine.Object.Instantiate(surfaceTemplate.ContentDescriptor);
            if (stationDescriptor == null)
            {
                throw new InvalidOperationException("Could not clone the vanilla Mars surface station descriptor.");
            }
            Data.Stations.AddRecord(StationId, new StationRecord
            {
                Id = StationId,
                ContentDescriptor = stationDescriptor,
                SpaceObjectId = surfaceTemplate.SpaceObjectId,
                InitialOwnerFactionId = FactionId,
                Power = 0,
                PowerGain = 2,
                // TechLevelGain is the station's science/technology progression output.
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

            // The station record is committed before its optional visual is changed.
            // A reflection issue with an icon field therefore cannot cancel faction registration.
            ApplyStationLogoSafely(stationDescriptor, "surface station");

            if (Data.StationBarter.GetRecord(StationId) == null)
            {
                StationBarterRecord surfaceBarterTemplate = Data.StationBarter.GetRecord("SinkholeOasis");

                List<string> corpProduce = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.CorpProduceItems);
                List<string> corpConsume = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.CorpAdditionalConsumeItems);
                List<string> civProduce = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.CivResProduceItems);
                List<string> civConsume = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.CivResAdditionalConsumeItems);
                List<string> quasiProduce = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.QuasiProduceItems);
                List<string> quasiConsume = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.QuasiAdditionalConsumeItems);
                List<string> pirateProduce = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.PiratesProduceItems);
                List<string> pirateConsume = surfaceBarterTemplate == null
                    ? new List<string>()
                    : CloneReceiptList(surfaceBarterTemplate.PiratesAdditionalConsumeItems);

                // Add a real scientific production loop to the corporate station.
                // lab_basic: AI modules -> research disks + tech progress.
                // device_science: research disks + welding machines -> scientific equipment.
                // use_science: scientific equipment -> additional tech progress.
                // lab_engineer: military parts -> prototype schematics + tech progress.
                AddReceiptOnce(corpProduce, "lab_basic");
                AddReceiptOnce(corpProduce, "device_science");
                AddReceiptOnce(corpProduce, "use_science");
                AddReceiptOnce(corpProduce, "lab_engineer");

                if (surfaceBarterTemplate == null)
                {
                    Debug.LogWarning("[GRK-12] No Sinkhole Oasis barter template was found; created the surface station with its own science receipts only.");
                }

                Data.StationBarter.AddRecord(StationId, new StationBarterRecord
                {
                    Id = StationId,
                    ContentDescriptor = null,
                    CorpProduceItems = corpProduce,
                    CorpAdditionalConsumeItems = corpConsume,
                    CivResProduceItems = civProduce,
                    CivResAdditionalConsumeItems = civConsume,
                    QuasiProduceItems = quasiProduce,
                    QuasiAdditionalConsumeItems = quasiConsume,
                    PiratesProduceItems = pirateProduce,
                    PiratesAdditionalConsumeItems = pirateConsume
                });

                Debug.Log("[GRK-12] Surface station barter registered. Corporate science receipts: lab_basic, device_science, use_science, lab_engineer.");
            }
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
