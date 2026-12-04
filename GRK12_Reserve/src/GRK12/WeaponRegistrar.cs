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
            new WeaponDefinition("grk12_aks74u", "АКС-74У", "military_assault_1", 2, 160, 2.7f, 6, 10, 0f, 1.5f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1", "rifle_3" }, new string[0],
                9, 0.10f, 0.15f, 30, 3, 110, 2, false, true),

            new WeaponDefinition("grk12_pm", "ПМ", "military_pistol_1", 1, 85, 0.73f, 3, 6, 0.03f, 1.5f,
                "Pistol", "Firearm", "Bullets", "small_basic_ammo", new[] { "pistol_1", "pistol_4" }, new string[0],
                6, 0.08f, 0.22f, 8, 2, 95, 2, true),
            new WeaponDefinition("grk12_aps", "АПС", "pmc_pistol_3", 3, 190, 1.02f, 4, 7, 0.04f, 1.55f,
                "Pistol", "Firearm", "Bullets", "small_basic_ammo", new[] { "pistol_3", "pistol_5" }, new string[0],
                7, 0.04f, 0.24f, 20, 3, 105, 2, true),

            new WeaponDefinition("grk12_ak74", "АК-74", "military_assault_1", 3, 260, 3.4f, 7, 12, 0.04f, 1.65f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_3", "rifle_6" }, new string[0],
                12, 0.16f, 0.16f, 30, 3, 135, 2, false),
            new WeaponDefinition("grk12_rpk74", "РПК-74", "army_hmg_1", 4, 390, 5.0f, 8, 13, 0.04f, 1.7f,
                "Machinegun", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_5", "rifle_8" }, new[] { "bipod" },
                13, 0.18f, 0.15f, 45, 4, 175, 2, false),
            new WeaponDefinition("grk12_pkm", "ПКМ", "army_hmg_1", 5, 520, 7.5f, 9, 15, 0.05f, 1.8f,
                "Machinegun", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_5", "rifle_8" }, new[] { "bipod", "suppressive_fire" },
                14, 0.12f, 0.17f, 100, 5, 210, 2, false),

            new WeaponDefinition("grk12_svd", "СВД", "army_sniper_2", 5, 540, 4.3f, 12, 19, 0.08f, 2.0f,
                "MarksmanRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1" }, new[] { "optic_sight" },
                16, 0.28f, 0.11f, 10, 4, 125, 2, false),
            new WeaponDefinition("grk12_vss", "ВСС «Винторез»", "army_sniper_2", 5, 575, 2.6f, 8, 13, 0.08f, 1.9f,
                "MarksmanRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_1" }, new[] { "suppressor", "optic_sight" },
                10, 0.24f, 0.15f, 10, 3, 115, 2, false),
            new WeaponDefinition("grk12_asval", "АС «Вал»", "military_assault_1", 5, 560, 3.2f, 8, 14, 0.06f, 1.8f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_3", "rifle_6" }, new[] { "suppressor" },
                10, 0.20f, 0.16f, 20, 3, 125, 2, false),
            new WeaponDefinition("grk12_bizon", "ПП-19 «Бизон»", "military_smg_1", 3, 265, 2.7f, 5, 9, 0.05f, 1.7f,
                "Smg", "Firearm", "Bullets", "small_basic_ammo", new[] { "pistol_3", "pistol_5" }, new string[0],
                8, 0.07f, 0.20f, 64, 4, 120, 2, false),
            new WeaponDefinition("grk12_ks23", "КС-23", "common_shotgun_2", 4, 340, 5.2f, 10, 17, 0.02f, 1.7f,
                "Shotgun", "Firearm", "Shells", "shotgun_shrapnel_ammo", new[] { "shotgun_narrow_1", "shotgun_wide_1" }, new[] { "single_load" },
                8, 0.04f, 0.18f, 4, 5, 90, 2, false),
            new WeaponDefinition("grk12_groza", "ОЦ-14 «Гроза»", "military_assault_1", 5, 475, 3.6f, 8, 14, 0.05f, 1.75f,
                "AssaultRifle", "Firearm", "Heavy", "rifle_basic_ammo", new[] { "rifle_3", "rifle_6" }, new string[0],
                10, 0.14f, 0.17f, 20, 3, 130, 2, false),

            // RPG-6 is temporarily mapped to the vanilla common rocket-launcher
            // model (RPG-7-like silhouette) as requested. It is not a custom model.
            new WeaponDefinition("grk12_rpg6", "РПГ-6", "common_rocketlauncher_1", 5, 650, 4.2f, 35, 75, 0.03f, 1.6f,
                "RocketLauncher", "Launcher", "Rocket", "rocket_basic_ammo", new[] { "launcher_1" }, new[] { "single_load" },
                8, 0.02f, 0.20f, 1, 5, 65, 2, false)
        };

        public static void RegisterAll(string modContentPath)
        {
            Debug.Log("[GRK-12] Registering arsenal. Weapon count: " + Arsenal.Length);
            foreach (WeaponDefinition definition in Arsenal)
            {
                RegisterWeapon(definition, modContentPath);
            }
        }

        private static void RegisterWeapon(WeaponDefinition definition, string modContentPath)
        {
            try
            {
                if (FindItem(definition.Id) != null)
                {
                    Debug.Log("[GRK-12] " + definition.Id + " is already registered; skipping duplicate.");
                    return;
                }

                BasePickupItemRecord donor = FindItem(definition.DonorId);
                if (donor == null || !IsWeaponRecord(donor))
                {
                    Debug.LogError("[GRK-12] Donor weapon '" + definition.DonorId + "' was not found for " + definition.Id + ".");
                    return;
                }

                BasePickupItemRecord clone = ShallowClone(donor) as BasePickupItemRecord;
                if (clone == null || !TrySetMember(clone, "Id", definition.Id))
                {
                    Debug.LogError("[GRK-12] Failed to clone or assign ID for " + definition.Id + ".");
                    return;
                }

                TrySetMember(clone, "ItemClass", "Weapon");
                TrySetMember(clone, "TechLevel", definition.TechLevel);
                TrySetMember(clone, "Price", definition.Price);
                TrySetMember(clone, "Weight", definition.Weight);
                TrySetMember(clone, "InventorySortOrder", definition.TechLevel);
                TrySetMember(clone, "InventoryWidthSize", definition.InventoryWidth);
                TrySetMember(clone, "WeaponClass", definition.WeaponClass);
                TrySetMember(clone, "WeaponSubClass", definition.WeaponSubClass);
                TrySetMember(clone, "IsMelee", false);
                TrySetStringCollection(clone, "Categories", new[] { FactionRegistrar.FactionId, CategoryMilitary });

                SetDamage(clone, definition.DamageMin, definition.DamageMax, definition.CritChance, definition.CritDamage);
                TrySetStringCollection(clone, "Firemodes", definition.Firemodes);
                TrySetStringCollection(clone, "Traits", definition.Traits);
                TrySetMember(clone, "RequiredAmmo", definition.RequiredAmmo);
                TrySetMember(clone, "DefaultAmmoId", definition.DefaultAmmoId);
                TrySetStringCollection(clone, "OverrideAmmo", new string[0]);
                TrySetMember(clone, "Range", definition.Range);
                TrySetMember(clone, "BonusAccuracy", definition.Accuracy);
                TrySetMember(clone, "BonusScatterAngle", 0f);
                TrySetMember(clone, "Falloff", definition.Falloff);
                TrySetMember(clone, "ReloadDuration", definition.Reload);
                TrySetMember(clone, "MagazineCapacity", definition.Magazine);
                TrySetMember(clone, "MinRandomAmmoCount", Math.Max(1, definition.Magazine / 6));
                TrySetMember(clone, "MaxDurability", definition.Durability);
                TrySetMember(clone, "MinDurabilityAfterRepair", 0);
                TrySetMember(clone, "Unbreakable", false);
                TrySetMember(clone, "IsImplicit", false);
                TrySetMember(clone, "CanPutInVest", definition.CanPutInVest);

                CloneAndRetargetDescriptor(donor, clone, definition, modContentPath);
                Data.Items.AddRecord(definition.Id, clone);
                Debug.Log("[GRK-12] Registered " + definition.Name + " (" + definition.Id + ") using vanilla donor '" + definition.DonorId + "'.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Registration failed for " + definition.Id + ": " + exception);
            }
        }

        private static BasePickupItemRecord FindItem(string id)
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

        private static bool IsWeaponRecord(BasePickupItemRecord record)
        {
            if (record == null) return false;
            if (record.GetType().Name.IndexOf("WeaponRecord", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            object itemClass = GetMember(record, "ItemClass");
            return itemClass != null && string.Equals(itemClass.ToString(), "Weapon", StringComparison.OrdinalIgnoreCase);
        }

        private static void SetDamage(BasePickupItemRecord record, int minDamage, int maxDamage, float critChance, float critDamage)
        {
            object damage = GetMember(record, "Damage");
            if (damage == null) return;
            object damageClone = ShallowClone(damage);
            if (damageClone == null) return;
            TrySetMember(damageClone, "minDmg", minDamage);
            TrySetMember(damageClone, "maxDmg", maxDamage);
            TrySetMember(damageClone, "critChance", critChance);
            TrySetMember(damageClone, "critDmg", critDamage);
            TrySetMember(record, "Damage", damageClone);
        }

        private static void CloneAndRetargetDescriptor(BasePickupItemRecord donor, BasePickupItemRecord clone,
            WeaponDefinition definition, string modContentPath)
        {
            // In Quasimorph 1.0.3 weapon records store their descriptor in ItemDesc.
            // ContentDescriptor is used by faction/station records, not weapon records.
            object descriptor = GetMember(donor, "ItemDesc") ?? GetMember(donor, "ContentDescriptor");
            if (descriptor == null)
            {
                Debug.LogError("[GRK-12] Donor '" + definition.DonorId + "' has no ItemDesc/ContentDescriptor; " + definition.Id + " cannot be registered correctly.");
                return;
            }

            object descriptorClone;
            UnityEngine.Object unityObject = descriptor as UnityEngine.Object;
            if (unityObject != null) descriptorClone = UnityEngine.Object.Instantiate(unityObject);
            else descriptorClone = ShallowClone(descriptor);

            if (descriptorClone == null)
            {
                Debug.LogError("[GRK-12] Could not clone weapon descriptor for " + definition.Id + ".");
                return;
            }

            TrySetMember(descriptorClone, "ItemId", definition.Id);
            bool itemDescAssigned = TrySetMember(clone, "ItemDesc", descriptorClone);
            if (!itemDescAssigned)
            {
                // Compatibility fallback for record variants exposing ContentDescriptor.
                itemDescAssigned = TrySetMember(clone, "ContentDescriptor", descriptorClone);
            }
            if (!itemDescAssigned)
            {
                Debug.LogError("[GRK-12] Could not assign cloned ItemDesc to " + definition.Id + ".");
            }

            if (definition.UseCustomIcon)
            {
                string iconPath = string.IsNullOrEmpty(modContentPath)
                    ? null
                    : Path.Combine(modContentPath, "content", "Weapons", "grk12_aks74u_sprite_icon.png");
                Debug.Log("[GRK-12] AKS-74U icon path: " + iconPath + "; exists: " + (!string.IsNullOrEmpty(iconPath) && File.Exists(iconPath)));
                Sprite smallIcon;
                Sprite icon = LoadInventorySprite(iconPath, out smallIcon);
                if (icon != null)
                {
                    bool mainAssigned = TrySetMember(descriptorClone, "_icon", icon);
                    bool smallAssigned = TrySetMember(descriptorClone, "_smallIcon", smallIcon);
                    Debug.Log("[GRK-12] AKS-74U icon assignment: main=" + mainAssigned + ", small=" + smallAssigned);
                }
            }

            WeaponDescriptor weaponDescriptor = descriptorClone as WeaponDescriptor;
            if (weaponDescriptor != null)
            {
                Data.Descriptors[WeaponDescriptorTable].AddDescriptor(definition.Id, weaponDescriptor);
                Debug.Log("[GRK-12] Registered WeaponDescriptor for " + definition.Id + "; ItemDesc assigned=" + itemDescAssigned + ".");
            }
            else
            {
                Debug.LogError("[GRK-12] Cloned descriptor for " + definition.Id + " is not a WeaponDescriptor (actual: " + descriptorClone.GetType().FullName + ").");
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
                Sprite icon = Sprite.Create(texture, spriteRect, new Vector2(0.5f, 0.5f), 200f);
                icon.name = "grk12_aks74u_sprite_icon";
                smallIcon = Sprite.Create(texture, spriteRect, new Vector2(0.5f, 0.5f), 100f);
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

        private static void TrySetStringCollection(object target, string memberName, string[] values)
        {
            if (target == null) return;
            Type targetType = target.GetType();
            Type collectionType = null;
            PropertyInfo property = targetType.GetProperty(memberName, MemberFlags);
            if (property != null && property.CanWrite) collectionType = property.PropertyType;
            FieldInfo field = FindFieldInHierarchy(targetType, memberName);
            if (collectionType == null && field != null && !field.IsInitOnly) collectionType = field.FieldType;
            if (collectionType == null) return;

            try
            {
                if (collectionType.IsArray)
                {
                    Array array = Array.CreateInstance(collectionType.GetElementType(), values.Length);
                    for (int i = 0; i < values.Length; i++) array.SetValue(ConvertValue(values[i], collectionType.GetElementType()), i);
                    TrySetMember(target, memberName, array);
                    return;
                }

                Type elementType = typeof(string);
                if (collectionType.IsGenericType)
                {
                    Type[] arguments = collectionType.GetGenericArguments();
                    if (arguments.Length == 1) elementType = arguments[0];
                }

                Type listType = typeof(List<>).MakeGenericType(elementType);
                IList list = Activator.CreateInstance(listType) as IList;
                if (list == null) return;
                foreach (string value in values) list.Add(ConvertValue(value, elementType));
                if (collectionType.IsAssignableFrom(listType))
                {
                    TrySetMember(target, memberName, list);
                    return;
                }

                IList existingList = GetMember(target, memberName) as IList;
                if (existingList != null)
                {
                    existingList.Clear();
                    foreach (string value in values) existingList.Add(ConvertValue(value, elementType));
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Could not set collection '" + memberName + "': " + exception.Message);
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
