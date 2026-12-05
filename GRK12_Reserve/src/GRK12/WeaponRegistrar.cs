using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// Registers the GRK-12 arsenal by cloning the closest compatible vanilla
    /// weapon records and descriptors. Until dedicated 3D models are authored,
    /// the cloned vanilla prefab, texture, floor sprite and sounds are retained.
    /// </summary>
    internal static class WeaponRegistrar
    {
        private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        private const string WeaponDescriptorTable = "rangeweapons";
        private const string CategoryMilitary = "Military";

        private const string WeaponAtlasFileName = "grk12_weapon_atlas.jfif";
        private const int WeaponAtlasColumns = 4;
        private const int WeaponAtlasRows = 4;
        private const int WeaponAtlasWeaponCount = 13;

        private static Texture2D _weaponAtlasTexture;
        private static Sprite[] _weaponAtlasIcons;
        private static Sprite[] _weaponAtlasSmallIcons;
        private static bool _weaponAtlasLoadAttempted;


        private sealed class WeaponDefinition
        {
            public readonly string Id;
            public readonly string Name;
            public readonly string DonorId;
            public readonly int TechLevel;
            public readonly int Price;
            public readonly float Weight;
            public readonly int DamageMin;
            public readonly int DamageMax;
            public readonly float CritChance;
            public readonly float CritDamage;
            public readonly string WeaponClass;
            public readonly string WeaponSubClass;
            public readonly string RequiredAmmo;
            public readonly string DefaultAmmoId;
            public readonly string[] Firemodes;
            public readonly string[] Traits;
            public readonly int Range;
            public readonly float Accuracy;
            public readonly float Falloff;
            public readonly int Magazine;
            public readonly int Reload;
            public readonly int Durability;
            public readonly int InventoryWidth;
            public readonly bool CanPutInVest;
            public readonly bool UseCustomIcon;

            public WeaponDefinition(string id, string name, string donorId, int techLevel, int price, float weight,
                int damageMin, int damageMax, float critChance, float critDamage, string weaponClass,
                string weaponSubClass, string requiredAmmo, string defaultAmmoId, string[] firemodes,
                string[] traits, int range, float accuracy, float falloff, int magazine, int reload,
                int durability, int inventoryWidth, bool canPutInVest, bool useCustomIcon = false)
            {
                Id = id; Name = name; DonorId = donorId; TechLevel = techLevel; Price = price; Weight = weight;
                DamageMin = damageMin; DamageMax = damageMax; CritChance = critChance; CritDamage = critDamage;
                WeaponClass = weaponClass; WeaponSubClass = weaponSubClass; RequiredAmmo = requiredAmmo;
                DefaultAmmoId = defaultAmmoId; Firemodes = firemodes; Traits = traits; Range = range;
                Accuracy = accuracy; Falloff = falloff; Magazine = magazine; Reload = reload;
                Durability = durability; InventoryWidth = inventoryWidth; CanPutInVest = canPutInVest;
                UseCustomIcon = useCustomIcon;
            }
        }

        // The donor IDs select actual 1.0.3 vanilla records. Their descriptors
        // retain the corresponding base-game prefab/model and temporary visuals.
        private static readonly WeaponDefinition[] Arsenal = new[]
        {
            new WeaponDefinition("grk12_pm", "ПМ", "military_pistol_1", 1, 90, 0.73f, 14, 22, 0.00f, 1.50f,
                "Pistol", "Firearm", "Bullets", "small_basic_ammo", new[] { "pistol_1" }, new string[0],
                5, 0.12f, 0.22f, 8, 2, 90, 2, true),
            new WeaponDefinition("grk12_aps", "АПС", "pmc_pistol_3", 2, 175, 1.02f, 16, 24, 0.00f, 1.55f,
                "Pistol", "Firearm", "Bullets", "small_basic_ammo", new[] { "pistol_1", "pistol_3" }, new string[0],
                5, 0.10f, 0.22f, 20, 3, 100, 2, true),
            new WeaponDefinition("grk12_aks74u", "АКС-74У", "military_assault_1", 2, 190, 2.7f, 18, 27, 0.00f, 1.55f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1", "rifle_3" }, new string[0],
                8, 0.16f, 0.18f, 30, 3, 105, 2, false, true),
            new WeaponDefinition("grk12_ak74", "АК-74", "military_assault_1", 3, 290, 3.4f, 23, 34, 0.01f, 1.65f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_3", "rifle_6" }, new string[0],
                10, 0.18f, 0.15f, 30, 3, 130, 2, false),
            new WeaponDefinition("grk12_bizon", "ПП-19 «Бизон»", "military_smg_1", 3, 250, 2.7f, 15, 23, 0.00f, 1.65f,
                "Smg", "Firearm", "Bullets", "small_basic_ammo", new[] { "pistol_3", "pistol_5" }, new string[0],
                7, 0.11f, 0.22f, 64, 4, 120, 2, false),
            new WeaponDefinition("grk12_rpk74", "РПК-74", "army_hmg_1", 4, 400, 5.0f, 23, 35, 0.01f, 1.70f,
                "Machinegun", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_5", "rifle_8" }, new[] { "bipod" },
                11, 0.20f, 0.14f, 45, 4, 165, 2, false),
            new WeaponDefinition("grk12_asval", "АС «Вал»", "military_assault_1", 4, 450, 3.2f, 22, 33, 0.02f, 1.80f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1", "rifle_3" }, new[] { "suppressor" },
                9, 0.21f, 0.15f, 20, 3, 130, 2, false),
            new WeaponDefinition("grk12_ks23", "КС-23", "common_shotgun_2", 4, 360, 5.2f, 31, 48, 0.00f, 1.65f,
                "Shotgun", "Firearm", "Shells", "shotgun_shrapnel_ammo", new[] { "shotgun_narrow_1", "shotgun_wide_1" }, new[] { "single_load" },
                5, 0.10f, 0.24f, 4, 5, 90, 2, false),
            new WeaponDefinition("grk12_pkm", "ПКМ", "army_hmg_1", 5, 560, 7.5f, 24, 36, 0.01f, 1.75f,
                "Machinegun", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_5", "rifle_8" }, new[] { "bipod", "suppressive_fire" },
                12, 0.13f, 0.15f, 100, 5, 190, 2, false),
            new WeaponDefinition("grk12_svd", "СВД", "army_sniper_2", 5, 600, 4.3f, 38, 56, 0.03f, 2.00f,
                "MarksmanRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1" }, new[] { "optic_sight" },
                12, 0.32f, 0.09f, 10, 4, 120, 2, false),
            new WeaponDefinition("grk12_vss", "ВСС «Винторез»", "army_sniper_2", 5, 590, 2.6f, 28, 40, 0.03f, 1.90f,
                "MarksmanRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1", "rifle_3" }, new[] { "suppressor", "optic_sight" },
                9, 0.28f, 0.12f, 10, 3, 115, 2, false),
            new WeaponDefinition("grk12_groza", "ОЦ-14 «Гроза»", "military_assault_1", 5, 500, 3.6f, 24, 36, 0.02f, 1.70f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_3", "rifle_6" }, new string[0],
                9, 0.17f, 0.16f, 20, 3, 125, 2, false),

            // RPG-6 deliberately retains the RPG-77-like vanilla launcher model.
            new WeaponDefinition("grk12_rpg6", "РПГ-6", "common_rocketlauncher_1", 5, 700, 4.2f, 55, 100, 0.00f, 1.60f,
                "RocketLauncher", "Launcher", "Rocket", "rocket_basic_ammo", new[] { "launcher_1" }, new[] { "single_load" },
                6, 0.07f, 0.20f, 1, 5, 60, 2, false)
        };

        internal static bool TryGetWeaponEconomy(string weaponId, out int techLevel, out int price)
        {
            foreach (WeaponDefinition definition in Arsenal)
            {
                if (string.Equals(definition.Id, weaponId, StringComparison.OrdinalIgnoreCase))
                {
                    techLevel = definition.TechLevel;
                    price = definition.Price;
                    return true;
                }
            }

            techLevel = 0;
            price = 0;
            return false;
        }


        private static int GetWeaponAtlasIndex(string weaponId)
        {
            switch (weaponId)
            {
                case "grk12_pm": return 0;
                case "grk12_aps": return 1;
                case "grk12_aks74u": return 2;
                case "grk12_ak74": return 3;
                case "grk12_bizon": return 4;
                case "grk12_rpk74": return 5;
                case "grk12_asval": return 6;
                case "grk12_ks23": return 7;
                case "grk12_pkm": return 8;
                case "grk12_svd": return 9;
                case "grk12_vss": return 10;
                case "grk12_groza": return 11;
                case "grk12_rpg6": return 12;
                default: return -1;
            }
        }

        private static bool EnsureWeaponAtlasLoaded(string modContentPath)
        {
            if (_weaponAtlasIcons != null && _weaponAtlasSmallIcons != null)
            {
                return true;
            }

            if (_weaponAtlasLoadAttempted)
            {
                return false;
            }
            _weaponAtlasLoadAttempted = true;

            string atlasPath = string.IsNullOrEmpty(modContentPath)
                ? null
                : Path.Combine(modContentPath, "content", "Weapons", WeaponAtlasFileName);

            if (string.IsNullOrEmpty(atlasPath) || !File.Exists(atlasPath))
            {
                Debug.LogWarning("[GRK-12] Weapon atlas was not found: " + atlasPath + ". Vanilla donor icons will be used.");
                return false;
            }

            Texture2D texture = null;
            Texture2D decodedTexture = null;
            try
            {
                byte[] imageBytes = File.ReadAllBytes(atlasPath);

                // Unity decodes JPEG/JFIF into RGB24. Copy it into a new RGBA32
                // texture before applying the white-to-transparent color key.
                decodedTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(decodedTexture, imageBytes))
                {
                    UnityEngine.Object.Destroy(decodedTexture);
                    decodedTexture = null;
                    Debug.LogError("[GRK-12] Could not decode the weapon atlas: " + atlasPath);
                    return false;
                }

                int atlasWidth = decodedTexture.width;
                int atlasHeight = decodedTexture.height;
                if (atlasWidth % WeaponAtlasColumns != 0 || atlasHeight % WeaponAtlasRows != 0)
                {
                    UnityEngine.Object.Destroy(decodedTexture);
                    decodedTexture = null;
                    Debug.LogError("[GRK-12] Weapon atlas dimensions must be divisible by 4. Actual: "
                        + atlasWidth + "x" + atlasHeight + ".");
                    return false;
                }

                texture = new Texture2D(atlasWidth, atlasHeight, TextureFormat.RGBA32, false);
                texture.SetPixels32(decodedTexture.GetPixels32());
                UnityEngine.Object.Destroy(decodedTexture);
                decodedTexture = null;

                texture.name = "grk12_weapon_atlas";
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 1;

                Color32[] pixels = texture.GetPixels32();
                RemoveNearWhiteBackground(pixels);
                texture.SetPixels32(pixels);
                texture.Apply(false, false);

                int cellWidth = texture.width / WeaponAtlasColumns;
                int cellHeight = texture.height / WeaponAtlasRows;
                _weaponAtlasIcons = new Sprite[WeaponAtlasWeaponCount];
                _weaponAtlasSmallIcons = new Sprite[WeaponAtlasWeaponCount];

                for (int index = 0; index < WeaponAtlasWeaponCount; index++)
                {
                    int rowFromTop = index / WeaponAtlasColumns;
                    int column = index % WeaponAtlasColumns;
                    int cellX = column * cellWidth;
                    int cellY = texture.height - ((rowFromTop + 1) * cellHeight);

                    // The final row contains only the RPG-6 sprite, so its scan area
                    // may extend a little into the three intentionally empty cells.
                    int extraRight = index == 12 ? 16 : 0;
                    Rect spriteRect;
                    if (!TryGetWeaponAtlasSpriteBounds(pixels, texture.width, texture.height,
                        cellX, cellY, cellWidth, cellHeight, extraRight, out spriteRect))
                    {
                        Debug.LogWarning("[GRK-12] Weapon atlas cell " + index
                            + " is empty or unreadable; this weapon will retain its donor icon.");
                        continue;
                    }

                    float mainPixelsPerUnit = cellWidth * 2f;
                    float smallPixelsPerUnit = cellWidth;

                    Sprite mainIcon = Sprite.Create(texture, spriteRect, new Vector2(0.5f, 0.5f), mainPixelsPerUnit);
                    Sprite smallIcon = Sprite.Create(texture, spriteRect, new Vector2(0.5f, 0.5f), smallPixelsPerUnit);
                    if (mainIcon == null || smallIcon == null)
                    {
                        if (mainIcon != null) UnityEngine.Object.Destroy(mainIcon);
                        if (smallIcon != null) UnityEngine.Object.Destroy(smallIcon);
                        continue;
                    }

                    mainIcon.name = "grk12_atlas_icon_" + index;
                    smallIcon.name = "grk12_atlas_small_icon_" + index;
                    _weaponAtlasIcons[index] = mainIcon;
                    _weaponAtlasSmallIcons[index] = smallIcon;
                }

                _weaponAtlasTexture = texture;
                int loadedCount = 0;
                for (int i = 0; i < WeaponAtlasWeaponCount; i++)
                {
                    if (_weaponAtlasIcons[i] != null && _weaponAtlasSmallIcons[i] != null) loadedCount++;
                }

                Debug.Log("[GRK-12] Loaded shared weapon atlas " + atlasPath + " ("
                    + texture.width + "x" + texture.height + "); created " + loadedCount
                    + "/" + WeaponAtlasWeaponCount + " in-memory sprites from one texture.");
                return loadedCount > 0;
            }
            catch (Exception exception)
            {
                if (decodedTexture != null) UnityEngine.Object.Destroy(decodedTexture);
                if (texture != null) UnityEngine.Object.Destroy(texture);
                _weaponAtlasTexture = null;
                _weaponAtlasIcons = null;
                _weaponAtlasSmallIcons = null;
                Debug.LogError("[GRK-12] Failed to load weapon atlas: " + exception);
                return false;
            }
        }

        private static void RemoveNearWhiteBackground(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                int min = Math.Min(pixel.r, Math.Min(pixel.g, pixel.b));
                int max = Math.Max(pixel.r, Math.Max(pixel.g, pixel.b));

                // The source atlas is JPEG/JFIF and therefore has no alpha channel.
                // Convert near-white background pixels into transparency while keeping
                // the dark, muted weapon palette intact.
                if (min >= 220 && max - min <= 30)
                {
                    // The weapon palette is substantially darker than the plain white sheet.
                    // A hard color key avoids leaving a pale JPEG halo around the sprites.
                    pixel.a = 0;
                    pixels[i] = pixel;
                }
            }
        }

        private static bool TryGetWeaponAtlasSpriteBounds(Color32[] pixels, int textureWidth, int textureHeight,
            int cellX, int cellY, int cellWidth, int cellHeight, int extraRight, out Rect spriteRect)
        {
            int minX = textureWidth;
            int minY = textureHeight;
            int maxX = -1;
            int maxY = -1;

            int scanRight = Math.Min(textureWidth - 1, cellX + cellWidth - 1 + extraRight);
            int scanTop = Math.Min(textureHeight - 1, cellY + cellHeight - 1);

            for (int y = cellY; y <= scanTop; y++)
            {
                for (int x = cellX; x <= scanRight; x++)
                {
                    if (pixels[y * textureWidth + x].a <= 16)
                    {
                        continue;
                    }

                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            if (maxX < minX || maxY < minY)
            {
                spriteRect = new Rect();
                return false;
            }

            const int padding = 4;
            minX = Math.Max(cellX, minX - padding);
            minY = Math.Max(cellY, minY - padding);
            maxX = Math.Min(scanRight, maxX + padding);
            maxY = Math.Min(scanTop, maxY + padding);

            spriteRect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
            return spriteRect.width > 0f && spriteRect.height > 0f;
        }

        public static void RegisterAll(string modContentPath)
        {
            bool atlasLoaded = EnsureWeaponAtlasLoaded(modContentPath);
            Debug.Log("[GRK-12] Weapon atlas initialization: " + atlasLoaded + ".");
            int registered = 0;
            int total = Arsenal.Length;
            Debug.Log("[GRK-12] Registering arsenal. Weapon count: " + total);

            foreach (WeaponDefinition definition in Arsenal)
            {
                if (RegisterWeapon(definition, modContentPath))
                {
                    registered++;
                }
            }

            Debug.Log("[GRK-12] Weapon registration completed: " + registered + "/" + total
                + " records have a faction category and a matching rangeweapons descriptor.");
        }

        private static bool RegisterWeapon(WeaponDefinition definition, string modContentPath)
        {
            try
            {
                BasePickupItemRecord existing = FindWeaponRecord(definition.Id);
                if (existing != null)
                {
                    WeaponDescriptor existingDescriptor =
                        Data.Descriptors[WeaponDescriptorTable].GetDescriptor(definition.Id) as WeaponDescriptor;
                    bool validExisting = existingDescriptor != null
                        && HasStringCollectionValue(existing, "Categories", FactionRegistrar.FactionId);

                    if (!validExisting)
                    {
                        Debug.LogError("[GRK-12] Existing item '" + definition.Id
                            + "' is incomplete: faction category or rangeweapons descriptor is missing.");
                    }
                    return validExisting;
                }

                BasePickupItemRecord donor = FindWeaponRecord(definition.DonorId);
                if (donor == null || !IsWeaponRecord(donor))
                {
                    Debug.LogError("[GRK-12] Donor weapon '" + definition.DonorId + "' was not found for " + definition.Id + ".");
                    return false;
                }

                BasePickupItemRecord clone = ShallowClone(donor) as BasePickupItemRecord;
                if (clone == null || !TrySetMember(clone, "Id", definition.Id))
                {
                    Debug.LogError("[GRK-12] Failed to clone or assign ID for " + definition.Id + ".");
                    return false;
                }

                TrySetMember(clone, "ItemClass", "Weapon");
                TrySetMember(clone, "InventorySortOrder", definition.TechLevel);
                TrySetMember(clone, "IsMelee", false);

                // These fields are required for the faction technology/gear list.
                // A partially configured record must not be inserted into Data.Items.
                bool requiredFieldsSet =
                    TrySetMember(clone, "TechLevel", definition.TechLevel)
                    && TrySetMember(clone, "Price", definition.Price)
                    && TrySetMember(clone, "Weight", definition.Weight)
                    && TrySetMember(clone, "InventoryWidthSize", definition.InventoryWidth)
                    && TrySetMember(clone, "WeaponClass", definition.WeaponClass)
                    && TrySetMember(clone, "WeaponSubClass", definition.WeaponSubClass)
                    && TrySetMember(clone, "RequiredAmmo", definition.RequiredAmmo)
                    && TrySetMember(clone, "DefaultAmmoId", definition.DefaultAmmoId)
                    && TrySetMember(clone, "Range", definition.Range)
                    && TrySetMember(clone, "ReloadDuration", definition.Reload)
                    && TrySetMember(clone, "MagazineCapacity", definition.Magazine)
                    && TrySetMember(clone, "MaxDurability", definition.Durability)
                    && TrySetMember(clone, "CanPutInVest", definition.CanPutInVest);

                if (!requiredFieldsSet)
                {
                    Debug.LogError("[GRK-12] Required weapon fields could not be assigned for " + definition.Id + "; record skipped.");
                    return false;
                }

                if (!HasStringCollectionValueAfterSet(clone, "Categories",
                        new[] { FactionRegistrar.FactionId, CategoryMilitary }))
                {
                    Debug.LogError("[GRK-12] Faction categories could not be assigned for " + definition.Id + "; record skipped.");
                    return false;
                }

                if (!SetDamage(clone, definition.DamageMin, definition.DamageMax,
                        definition.CritChance, definition.CritDamage))
                {
                    Debug.LogError("[GRK-12] Damage data could not be assigned for " + definition.Id + "; record skipped.");
                    return false;
                }

                if (!TrySetStringCollection(clone, "Firemodes", definition.Firemodes)
                    || !TrySetStringCollection(clone, "Traits", definition.Traits)
                    || !TrySetStringCollection(clone, "OverrideAmmo", new string[0]))
                {
                    Debug.LogError("[GRK-12] Weapon collections could not be assigned for " + definition.Id + "; record skipped.");
                    return false;
                }

                TrySetMember(clone, "BonusAccuracy", definition.Accuracy);
                TrySetMember(clone, "BonusScatterAngle", 0f);
                TrySetMember(clone, "Falloff", definition.Falloff);
                TrySetMember(clone, "MinRandomAmmoCount", Math.Max(1, definition.Magazine / 6));
                TrySetMember(clone, "MinDurabilityAfterRepair", 0);
                TrySetMember(clone, "Unbreakable", false);

                if (!CloneAndRetargetDescriptor(donor, clone, definition, modContentPath))
                {
                    Debug.LogError("[GRK-12] Weapon '" + definition.Id
                        + "' was not added because its descriptor could not be indexed.");
                    return false;
                }

                Data.Items.AddRecord(definition.Id, clone);

                BasePickupItemRecord registeredItem = FindWeaponRecord(definition.Id);
                WeaponDescriptor registeredDescriptor =
                    Data.Descriptors[WeaponDescriptorTable].GetDescriptor(definition.Id) as WeaponDescriptor;

                if (registeredItem == null || registeredDescriptor == null
                    || !HasStringCollectionValue(registeredItem, "Categories", FactionRegistrar.FactionId))
                {
                    Debug.LogError("[GRK-12] Post-registration validation failed for " + definition.Id + ".");
                    return false;
                }

                Debug.Log("[GRK-12] Registered " + definition.Name + " (" + definition.Id
                    + ") | tech=" + definition.TechLevel + " | price=" + definition.Price
                    + " | damage=" + definition.DamageMin + "-" + definition.DamageMax
                    + " | range=" + definition.Range + " | magazine=" + definition.Magazine
                    + " | reload=" + definition.Reload + " | firemodes=" + string.Join(",", definition.Firemodes)
                    + " | faction category and rangeweapons descriptor validated.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Registration failed for " + definition.Id + ": " + exception);
                return false;
            }
        }

        private static bool HasStringCollectionValueAfterSet(object target, string memberName, string[] expectedValues)
        {
            if (!TrySetStringCollection(target, memberName, expectedValues))
            {
                return false;
            }

            foreach (string expected in expectedValues)
            {
                if (!HasStringCollectionValue(target, memberName, expected))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool HasStringCollectionValue(object target, string memberName, string expectedValue)
        {
            object value = GetMember(target, memberName);
            IEnumerable values = value as IEnumerable;
            if (values == null)
            {
                return false;
            }

            foreach (object entry in values)
            {
                if (entry != null && string.Equals(entry.ToString(), expectedValue, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        internal static BasePickupItemRecord FindItem(string id)
        {
            foreach (BasePickupItemRecord root in Data.Items.Records)
            {
                if (root == null) continue;
                if (string.Equals(root.Id, id, StringComparison.OrdinalIgnoreCase)) return root;

                CompositeItemRecord composite = root as CompositeItemRecord;
                if (composite == null || composite.Records == null) continue;
                foreach (BasePickupItemRecord child in composite.Records)
                {
                    if (child != null && string.Equals(child.Id, id, StringComparison.OrdinalIgnoreCase)) return child;
                }
            }
            return null;
        }

        internal static BasePickupItemRecord FindWeaponRecord(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            foreach (BasePickupItemRecord root in Data.Items.Records)
            {
                if (root == null) continue;

                // Prefer a nested WeaponRecord over its CompositeItemRecord wrapper.
                CompositeItemRecord composite = root as CompositeItemRecord;
                if (composite != null && composite.Records != null)
                {
                    foreach (BasePickupItemRecord child in composite.Records)
                    {
                        if (child != null
                            && string.Equals(child.Id, id, StringComparison.OrdinalIgnoreCase)
                            && IsWeaponRecord(child))
                        {
                            return child;
                        }
                    }
                }

                if (string.Equals(root.Id, id, StringComparison.OrdinalIgnoreCase)
                    && IsWeaponRecord(root))
                {
                    return root;
                }
            }

            return null;
        }

        private static bool IsWeaponRecord(BasePickupItemRecord record)
        {
            if (record == null) return false;
            if (record.GetType().Name.IndexOf("WeaponRecord", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            object itemClass = GetMember(record, "ItemClass");
            return itemClass != null && string.Equals(itemClass.ToString(), "Weapon", StringComparison.OrdinalIgnoreCase);
        }

        private static bool SetDamage(BasePickupItemRecord record, int minDamage, int maxDamage, float critChance, float critDamage)
        {
            object damage = GetMember(record, "Damage");
            if (damage == null) return false;

            object damageClone = ShallowClone(damage);
            if (damageClone == null) return false;

            bool valuesSet =
                TrySetMember(damageClone, "minDmg", minDamage)
                && TrySetMember(damageClone, "maxDmg", maxDamage)
                && TrySetMember(damageClone, "critChance", critChance)
                && TrySetMember(damageClone, "critDmg", critDamage);

            if (!valuesSet || !TrySetMember(record, "Damage", damageClone))
            {
                return false;
            }

            object assignedDamage = GetMember(record, "Damage");
            return assignedDamage != null;
        }

        private static bool CloneAndRetargetDescriptor(BasePickupItemRecord donor, BasePickupItemRecord clone,
            WeaponDefinition definition, string modContentPath)
        {
            object descriptor = GetMember(donor, "ItemDesc") ?? GetMember(donor, "ContentDescriptor");
            if (descriptor == null)
            {
                Debug.LogError("[GRK-12] Donor '" + definition.DonorId + "' has no weapon descriptor for " + definition.Id + ".");
                return false;
            }

            object descriptorClone;
            UnityEngine.Object unityObject = descriptor as UnityEngine.Object;
            if (unityObject != null)
            {
                descriptorClone = UnityEngine.Object.Instantiate(unityObject);
            }
            else
            {
                descriptorClone = ShallowClone(descriptor);
            }

            if (descriptorClone == null)
            {
                Debug.LogError("[GRK-12] Could not clone weapon descriptor for " + definition.Id + ".");
                return false;
            }

            TrySetMember(descriptorClone, "ItemId", definition.Id);

            bool itemDescAssigned = TrySetMember(clone, "ItemDesc", descriptorClone);
            if (!itemDescAssigned)
            {
                itemDescAssigned = TrySetMember(clone, "ContentDescriptor", descriptorClone);
            }

            object assignedItemDesc = GetMember(clone, "ItemDesc");
            if (!itemDescAssigned || !object.ReferenceEquals(assignedItemDesc, descriptorClone))
            {
                Debug.LogError("[GRK-12] Cloned descriptor was not assigned to ItemDesc for " + definition.Id + ".");
                return false;
            }


            bool atlasIconApplied = false;
            int atlasIndex = GetWeaponAtlasIndex(definition.Id);
            if (atlasIndex >= 0
                && _weaponAtlasIcons != null && _weaponAtlasSmallIcons != null
                && atlasIndex < _weaponAtlasIcons.Length)
            {
                Sprite atlasIcon = _weaponAtlasIcons[atlasIndex];
                Sprite atlasSmallIcon = _weaponAtlasSmallIcons[atlasIndex];
                if (atlasIcon != null && atlasSmallIcon != null)
                {
                    object donorMainIcon = GetMember(descriptor, "_icon");
                    object donorSmallIcon = GetMember(descriptor, "_smallIcon");
                    bool mainAssigned = TrySetMember(descriptorClone, "_icon", atlasIcon);
                    bool smallAssigned = TrySetMember(descriptorClone, "_smallIcon", atlasSmallIcon);

                    if (mainAssigned && smallAssigned)
                    {
                        atlasIconApplied = true;
                        Debug.Log("[GRK-12] " + definition.Id + " uses weapon atlas cell " + atlasIndex + ".");
                    }
                    else
                    {
                        // Keep the descriptor pair consistent if only one field was writable.
                        TrySetMember(descriptorClone, "_icon", donorMainIcon);
                        TrySetMember(descriptorClone, "_smallIcon", donorSmallIcon);
                        Debug.LogWarning("[GRK-12] Could not assign both atlas icon fields for "
                            + definition.Id + "; using the vanilla donor pair.");
                    }
                }
            }

            // Preserve the old standalone AKS-74U image only as a fallback if the
            // shared atlas is unavailable or its AKS-74U cell could not be read.
            if (!atlasIconApplied && definition.UseCustomIcon)
            {
                string iconPath = string.IsNullOrEmpty(modContentPath)
                    ? null
                    : Path.Combine(modContentPath, "content", "Weapons", "grk12_aks74u_sprite_icon.png");

                Sprite fallbackSmallIcon;
                Sprite fallbackIcon = LoadInventorySprite(iconPath, out fallbackSmallIcon);
                if (fallbackIcon != null && fallbackSmallIcon != null)
                {
                    object donorMainIcon = GetMember(descriptor, "_icon");
                    object donorSmallIcon = GetMember(descriptor, "_smallIcon");
                    bool mainAssigned = TrySetMember(descriptorClone, "_icon", fallbackIcon);
                    bool smallAssigned = TrySetMember(descriptorClone, "_smallIcon", fallbackSmallIcon);

                    if (!mainAssigned || !smallAssigned)
                    {
                        TrySetMember(descriptorClone, "_icon", donorMainIcon);
                        TrySetMember(descriptorClone, "_smallIcon", donorSmallIcon);
                        Debug.LogWarning("[GRK-12] Could not assign AKS-74U fallback icon pair; donor icon remains active.");
                    }
                    else
                    {
                        Debug.Log("[GRK-12] Loaded legacy AKS-74U fallback icon " + iconPath + ".");
                    }
                }
                else
                {
                    Debug.LogWarning("[GRK-12] AKS-74U atlas and fallback icon are unavailable; using donor icon.");
                }
            }

            object mainIcon = GetMember(descriptorClone, "_icon");
            object descriptorSmallIcon = GetMember(descriptorClone, "_smallIcon");
            if (mainIcon == null || descriptorSmallIcon == null)
            {
                Debug.LogError("[GRK-12] Weapon descriptor for " + definition.Id
                    + " has no complete main/small icon pair after donor/custom icon assignment.");
                return false;
            }

            WeaponDescriptor weaponDescriptor = descriptorClone as WeaponDescriptor;
            if (weaponDescriptor == null)
            {
                Debug.LogError("[GRK-12] Descriptor for " + definition.Id + " is not a WeaponDescriptor (actual: "
                    + descriptorClone.GetType().FullName + ").");
                return false;
            }

            try
            {
                var descriptorTable = Data.Descriptors[WeaponDescriptorTable];
                if (descriptorTable == null)
                {
                    Debug.LogError("[GRK-12] Descriptor table '" + WeaponDescriptorTable + "' is null.");
                    return false;
                }

                descriptorTable.AddDescriptor(definition.Id, weaponDescriptor);

                WeaponDescriptor indexedDescriptor =
                    descriptorTable.GetDescriptor(definition.Id) as WeaponDescriptor;

                if (!object.ReferenceEquals(indexedDescriptor, weaponDescriptor))
                {
                    Debug.LogError("[GRK-12] Descriptor table did not return the descriptor registered for " + definition.Id + ".");
                    return false;
                }

                Debug.Log("[GRK-12] Indexed WeaponDescriptor for " + definition.Id + " in " + WeaponDescriptorTable + ".");
                if (atlasIconApplied)
                {
                    Debug.Log("[GRK-12] " + definition.Id + " is using its shared weapon-atlas sprite.");
                }
                else
                {
                    Debug.Log("[GRK-12] " + definition.Id + " is using vanilla donor visuals from '" + definition.DonorId + "'.");
                }
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Descriptor indexing failed for " + definition.Id + ": " + exception);
                return false;
            }
        }

        private static Sprite LoadInventorySprite(string fullPath, out Sprite smallIcon)
        {
            smallIcon = null;
            if (string.IsNullOrEmpty(fullPath) || !File.Exists(fullPath))
            {
                Debug.LogWarning("[GRK-12] AKS-74U inventory sprite not found: " + fullPath);
                return null;
            }

            try
            {
                byte[] imageBytes = File.ReadAllBytes(fullPath);
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, imageBytes))
                {
                    UnityEngine.Object.Destroy(texture);
                    Debug.LogWarning("[GRK-12] Failed to decode AKS-74U inventory sprite: " + fullPath);
                    return null;
                }

                texture.name = "grk12_aks74u_sprite_icon_texture";
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.anisoLevel = 1;

                Rect spriteRect = new Rect(0f, 0f, texture.width, texture.height);

                // The replacement sprite is high-resolution (1456x720), while the previous
                // in-game icon was 100x50. Scale PPU with texture width so both sprites occupy
                // the same UI/world dimensions instead of making the technology cards enormous.
                float iconPixelsPerUnit = Math.Max(1f, texture.width * 2f);
                float smallIconPixelsPerUnit = Math.Max(1f, texture.width);

                Sprite icon = Sprite.Create(texture, spriteRect, new Vector2(0.5f, 0.5f), iconPixelsPerUnit);
                icon.name = "grk12_aks74u_sprite_icon";
                smallIcon = Sprite.Create(texture, spriteRect, new Vector2(0.5f, 0.5f), smallIconPixelsPerUnit);
                smallIcon.name = "grk12_aks74u_sprite_small_icon";
                return icon;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Failed to load AKS-74U inventory sprite: " + exception.Message);
                return null;
            }
        }

        private static FieldInfo FindFieldInHierarchy(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(name, MemberFlags | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        private static object GetMember(object target, string name)
        {
            if (target == null) return null;
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, MemberFlags);
            if (property != null && property.GetIndexParameters().Length == 0)
            {
                try { return property.GetValue(target, null); } catch { }
            }
            FieldInfo field = FindFieldInHierarchy(type, name);
            if (field != null)
            {
                try { return field.GetValue(target); } catch { }
            }
            return null;
        }

        private static bool TrySetMember(object target, string name, object value)
        {
            if (target == null) return false;
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, MemberFlags);
            if (property != null && property.CanWrite && property.GetIndexParameters().Length == 0)
            {
                try
                {
                    property.SetValue(target, ConvertValue(value, property.PropertyType), null);
                    return true;
                }
                catch { }
            }

            FieldInfo field = FindFieldInHierarchy(type, name);
            if (field != null && !field.IsInitOnly)
            {
                try
                {
                    field.SetValue(target, ConvertValue(value, field.FieldType));
                    return true;
                }
                catch { }
            }
            return false;
        }

        private static bool TrySetStringCollection(object target, string memberName, string[] values)
        {
            if (target == null) return false;

            Type targetType = target.GetType();
            Type collectionType = null;
            PropertyInfo property = targetType.GetProperty(memberName, MemberFlags);
            if (property != null && property.CanWrite)
            {
                collectionType = property.PropertyType;
            }

            FieldInfo field = FindFieldInHierarchy(targetType, memberName);
            if (collectionType == null && field != null && !field.IsInitOnly)
            {
                collectionType = field.FieldType;
            }

            if (collectionType == null)
            {
                return false;
            }

            try
            {
                if (collectionType.IsArray)
                {
                    Type elementType = collectionType.GetElementType();
                    Array array = Array.CreateInstance(elementType, values.Length);
                    for (int i = 0; i < values.Length; i++)
                    {
                        array.SetValue(ConvertValue(values[i], elementType), i);
                    }
                    return TrySetMember(target, memberName, array);
                }

                Type elementTypeForList = typeof(string);
                if (collectionType.IsGenericType)
                {
                    Type[] arguments = collectionType.GetGenericArguments();
                    if (arguments.Length == 1)
                    {
                        elementTypeForList = arguments[0];
                    }
                }

                Type listType = typeof(List<>).MakeGenericType(elementTypeForList);
                IList list = Activator.CreateInstance(listType) as IList;
                if (list == null)
                {
                    return false;
                }

                foreach (string value in values)
                {
                    list.Add(ConvertValue(value, elementTypeForList));
                }

                if (collectionType.IsAssignableFrom(listType))
                {
                    return TrySetMember(target, memberName, list);
                }

                // Support concrete IList implementations without touching a collection
                // that may still be shared with the vanilla donor after MemberwiseClone.
                if (!collectionType.IsAbstract && !collectionType.IsInterface
                    && typeof(IList).IsAssignableFrom(collectionType))
                {
                    IList concreteList = Activator.CreateInstance(collectionType) as IList;
                    if (concreteList == null)
                    {
                        return false;
                    }

                    foreach (string value in values)
                    {
                        concreteList.Add(ConvertValue(value, elementTypeForList));
                    }
                    return TrySetMember(target, memberName, concreteList);
                }

                return false;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Could not set collection '" + memberName + "': " + exception.Message);
                return false;
            }
        }

        private static object ConvertValue(object value, Type destinationType)
        {
            if (value == null) return null;
            Type actualType = Nullable.GetUnderlyingType(destinationType) ?? destinationType;
            if (actualType.IsInstanceOfType(value)) return value;
            if (actualType.IsEnum) return Enum.Parse(actualType, value.ToString(), true);
            return Convert.ChangeType(value, actualType);
        }

        private static object ShallowClone(object source)
        {
            if (source == null) return null;
            MethodInfo method = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            return method.Invoke(source, null);
        }
    }
}
