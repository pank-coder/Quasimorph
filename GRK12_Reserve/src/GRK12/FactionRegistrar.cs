using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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

        internal static void RegisterFactionAndMarsStation()
        {
            if (_registered)
            {
                Debug.Log("[GRK-12] Faction/station registration already ran in this session.");
                return;
            }

            try
            {
                // Register each record independently. This also repairs a partial
                // load (for example, faction exists but station did not) without
                // attempting to insert duplicate IDs.
                RegisterAlliance();
                RegisterFaction();
                RegisterFactionQuestline();
                RegisterMarsStation();
                RegisterFactionRewards();
                RegisterUnitDrops();

                _registered = true;
                Debug.Log("[GRK-12] Registered faction GRK-12 and Mars station 'Pole'.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Faction/station registration failed: " + exception);
            }
        }

        private static void RegisterAlliance()
        {
            if (Data.Alliances.GetRecord(AllianceId) != null)
            {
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
            Data.Descriptors["alliances"].AddDescriptor(AllianceId, descriptor);
        }

        private static void RegisterFaction()
        {
            if (Data.Factions.GetRecord(FactionId) != null)
            {
                Debug.Log("[GRK-12] Faction record already exists; leaving it intact.");
                return;
            }

            FactionDescriptor sourceFactionDescriptor = Data.Descriptors["factions"].GetDescriptor("RealWare") as FactionDescriptor;
            PortraitDescriptor sourcePortrait = Data.Descriptors["portraits"].GetDescriptor("faction_RealWare") as PortraitDescriptor;

            if (sourceFactionDescriptor == null)
            {
                throw new InvalidOperationException("Could not find the vanilla RealWare faction descriptor.");
            }
            if (sourcePortrait == null)
            {
                throw new InvalidOperationException("Could not find the vanilla RealWare portrait descriptor.");
            }

            FactionDescriptor factionDescriptor = UnityEngine.Object.Instantiate(sourceFactionDescriptor);
            PortraitDescriptor portrait = UnityEngine.Object.Instantiate(sourcePortrait);

            Data.Portraits.AddRecord("faction_" + FactionId, new()
            {
                Id = "faction_" + FactionId,
                ContentDescriptor = portrait
            });
            Data.Descriptors["portraits"].AddDescriptor("faction_" + FactionId, portrait);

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
            Data.Descriptors["factions"].AddDescriptor(FactionId, factionDescriptor);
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

            // ShuCenter is an existing Mars orbital station. Reusing its
            // descriptor and mission template keeps the first test independent
            // from custom textures and custom map packs.
            StationRecord marsTemplate = Data.Stations.GetRecord("ShuCenter");
            if (marsTemplate == null)
            {
                throw new InvalidOperationException("Could not find vanilla Mars station template 'ShuCenter'.");
            }

            Data.Stations.AddRecord(StationId, new StationRecord
            {
                Id = StationId,
                ContentDescriptor = marsTemplate.ContentDescriptor,
                SpaceObjectId = "mars",
                InitialOwnerFactionId = FactionId,
                Power = 0,
                PowerGain = 2,
                TechLevelGain = 1,
                UncapturableByDefault = false,
                CaptureChance = 0.2f,
                MissionTemplateId = marsTemplate.MissionTemplateId,
                MissionNameTemplateId = marsTemplate.MissionNameTemplateId,
                BramfaturaId = marsTemplate.BramfaturaId,
                StationType = "SpaceStation",
                SpaceObjectItemDropPercent = 0.1f,
                InitialPopulation = 35000,
                MaxPopulation = 50000,
                SpawnOnStart = true
            });

            if (Data.StationBarter.GetRecord(StationId) == null)
            {
                Data.StationBarter.AddRecord(StationId, new StationBarterRecord
                {
                    Id = StationId,
                    ContentDescriptor = null,
                    CorpProduceItems = [],
                    CorpAdditionalConsumeItems = [],
                    CivResProduceItems = [],
                    CivResAdditionalConsumeItems = [],
                    QuasiProduceItems = [],
                    QuasiAdditionalConsumeItems = [],
                    PiratesProduceItems = [],
                    PiratesAdditionalConsumeItems = []
                });
            }
        }

        private static void RegisterFactionRewards()
        {
            IDictionary factionTables = GetFactionDropTables();

            Dictionary<int, List<ContentDropRecord>> equipment =
                GetOrCreateDropTable(factionTables, FactionId + "_rewardEquipment");

            // Values are aligned with vanilla corporate reward tables.
            AddDropReward(equipment, 1, "grk12_pm", 30, 100);
            AddDropReward(equipment, 2, "grk12_aps", 25, 200);
            AddDropReward(equipment, 2, "grk12_aks74u", 30, 180);
            AddDropReward(equipment, 3, "grk12_ak74", 35, 280);
            AddDropReward(equipment, 3, "grk12_bizon", 35, 240);
            AddDropReward(equipment, 4, "grk12_rpk74", 35, 400);
            AddDropReward(equipment, 4, "grk12_asval", 30, 500);
            AddDropReward(equipment, 4, "grk12_ks23", 25, 350);
            AddDropReward(equipment, 5, "grk12_pkm", 25, 600);
            AddDropReward(equipment, 5, "grk12_svd", 25, 600);
            AddDropReward(equipment, 5, "grk12_vss", 20, 625);
            AddDropReward(equipment, 5, "grk12_groza", 25, 550);
            AddDropReward(equipment, 5, "grk12_rpg6", 12, 750);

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
