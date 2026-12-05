using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// Adds the company technology blueprint required by the corporation Technology screen.
    /// Vanilla corporations expose one faction-specific DatadiskRecord (for example rwa_chip),
    /// categorized with the faction ID and registered in the datadisks descriptor collection.
    /// </summary>
    internal static class TechnologyRegistrar
    {
        internal const string CompanyChipId = "grk12_reserve_chip";
        private const string DonorChipId = "rwa_chip";
        private const BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;

        private static readonly string[] UnlockIds =
        {
            "grk12_pm",
            "grk12_aps",
            "grk12_aks74u",
            "grk12_ak74",
            "grk12_bizon",
            "grk12_rpk74",
            "grk12_asval",
            "grk12_ks23",
            "grk12_pkm",
            "grk12_svd",
            "grk12_vss",
            "grk12_groza",
            "grk12_rpg6"
        };

        internal static bool RegisterCompanyTechChip()
        {
            try
            {
                CompositeItemRecord existingComposite = Data.Items.GetRecord(CompanyChipId) as CompositeItemRecord;
                DatadiskRecord existing = existingComposite == null
                    ? null
                    : existingComposite.GetRecord<DatadiskRecord>();

                if (existing != null)
                {
                    object existingDescriptor = Data.Descriptors["datadisks"].GetDescriptor(CompanyChipId);
                    bool valid = existingDescriptor != null
                        && HasValue(existing, "Categories", FactionRegistrar.FactionId)
                        && ContainsAll(existing, "UnlockIds", UnlockIds);

                    Debug.Log(valid
                        ? "[GRK-12] Company technology chip is already registered and valid."
                        : "[GRK-12] Existing company technology chip is incomplete; keeping it unchanged.");
                    return valid;
                }

                CompositeItemRecord donorComposite = Data.Items.GetRecord(DonorChipId) as CompositeItemRecord;
                DatadiskRecord donor = donorComposite == null
                    ? null
                    : donorComposite.GetRecord<DatadiskRecord>();

                if (donor == null)
                {
                    Debug.LogError("[GRK-12] Could not find vanilla company datadisk '" + DonorChipId + "'.");
                    return false;
                }

                DatadiskRecord clone = ShallowClone(donor) as DatadiskRecord;
                if (clone == null)
                {
                    Debug.LogError("[GRK-12] Could not clone vanilla company datadisk.");
                    return false;
                }

                bool fieldsSet =
                    TrySetMember(clone, "Id", CompanyChipId)
                    && TrySetMember(clone, "TechLevel", 10)
                    && TrySetMember(clone, "Price", 650)
                    && TrySetMember(clone, "Weight", 0.1f)
                    && TrySetMember(clone, "InventoryWidthSize", 1)
                    && TrySetMember(clone, "ItemClass", "Blueprint")
                    && TrySetMember(clone, "CanPutInVest", false)
                    && TrySetMember(clone, "UnlockType", "ProductionItem")
                    && TrySetStringCollection(clone, "Categories", new[] { FactionRegistrar.FactionId })
                    && TrySetStringCollection(clone, "UnlockIds", UnlockIds);

                if (!fieldsSet)
                {
                    Debug.LogError("[GRK-12] Required fields for company datadisk could not be assigned.");
                    return false;
                }

                foreach (string unlockId in UnlockIds)
                {
                    if (WeaponRegistrar.FindWeaponRecord(unlockId) == null)
                    {
                        Debug.LogError("[GRK-12] Company chip references missing item '" + unlockId + "'.");
                        return false;
                    }

                    WeaponDescriptor weaponDescriptor =
                        Data.Descriptors["rangeweapons"].GetDescriptor(unlockId) as WeaponDescriptor;
                    if (weaponDescriptor == null)
                    {
                        Debug.LogError("[GRK-12] Company chip references item '" + unlockId
                            + "' without a rangeweapons descriptor.");
                        return false;
                    }
                }

                object donorDescriptor = GetMember(donor, "ItemDesc") ?? GetMember(donor, "ContentDescriptor");
                UnityEngine.Object donorUnityObject = donorDescriptor as UnityEngine.Object;
                if (donorUnityObject == null)
                {
                    Debug.LogError("[GRK-12] Vanilla company chip has no Unity descriptor.");
                    return false;
                }

                UnityEngine.Object descriptorClone = UnityEngine.Object.Instantiate(donorUnityObject);
                if (descriptorClone == null)
                {
                    Debug.LogError("[GRK-12] Could not clone company datadisk descriptor.");
                    return false;
                }

                TrySetMember(descriptorClone, "ItemId", CompanyChipId);

                bool descriptorAssigned = TrySetMember(clone, "ContentDescriptor", descriptorClone);
                if (!descriptorAssigned)
                {
                    descriptorAssigned = TrySetMember(clone, "ItemDesc", descriptorClone);
                }

                object itemDescriptor = GetMember(clone, "ItemDesc");
                if (!descriptorAssigned || !object.ReferenceEquals(itemDescriptor, descriptorClone))
                {
                    Debug.LogError("[GRK-12] Company datadisk descriptor could not be assigned.");
                    return false;
                }

                Data.Descriptors["datadisks"].AddDescriptor(CompanyChipId, clone.ItemDesc);
                object indexedDescriptor = Data.Descriptors["datadisks"].GetDescriptor(CompanyChipId);
                if (!object.ReferenceEquals(indexedDescriptor, itemDescriptor))
                {
                    Debug.LogError("[GRK-12] Company datadisk descriptor was not indexed under '" + CompanyChipId + "'.");
                    return false;
                }

                Data.Items.AddRecord(CompanyChipId, clone);

                CompositeItemRecord registeredComposite = Data.Items.GetRecord(CompanyChipId) as CompositeItemRecord;
                DatadiskRecord registered = registeredComposite == null
                    ? null
                    : registeredComposite.GetRecord<DatadiskRecord>();

                if (registered == null
                    || !HasValue(registered, "Categories", FactionRegistrar.FactionId)
                    || !ContainsAll(registered, "UnlockIds", UnlockIds))
                {
                    Debug.LogError("[GRK-12] Company technology chip failed post-registration validation.");
                    return false;
                }

                Debug.Log("[GRK-12] Registered company technology chip '" + CompanyChipId
                    + "' with " + UnlockIds.Length + " unlocked GRK-12 items.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Company technology chip registration failed: " + exception);
                return false;
            }
        }

        private static bool ContainsAll(object target, string memberName, string[] expected)
        {
            object value = GetMember(target, memberName);
            IEnumerable entries = value as IEnumerable;
            if (entries == null) return false;

            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (object entry in entries)
            {
                if (entry != null) found.Add(entry.ToString());
            }

            foreach (string id in expected)
            {
                if (!found.Contains(id)) return false;
            }
            return true;
        }

        private static bool HasValue(object target, string memberName, string expected)
        {
            object value = GetMember(target, memberName);
            IEnumerable entries = value as IEnumerable;
            if (entries == null) return false;

            foreach (object entry in entries)
            {
                if (entry != null && string.Equals(entry.ToString(), expected, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool TrySetStringCollection(object target, string memberName, string[] values)
        {
            Type targetType = target.GetType();
            PropertyInfo property = targetType.GetProperty(memberName, MemberFlags);
            FieldInfo field = FindField(targetType, memberName);
            if (field == null && property != null)
            {
                field = FindBackingField(targetType, memberName);
            }

            Type collectionType = property != null
                ? property.PropertyType
                : field != null ? field.FieldType : null;

            if (collectionType == null) return false;

            try
            {
                if (collectionType.IsArray)
                {
                    Array array = Array.CreateInstance(collectionType.GetElementType(), values.Length);
                    for (int i = 0; i < values.Length; i++) array.SetValue(values[i], i);
                    return TrySetMember(target, memberName, array);
                }

                Type elementType = typeof(string);
                if (collectionType.IsGenericType)
                {
                    Type[] args = collectionType.GetGenericArguments();
                    if (args.Length == 1) elementType = args[0];
                }

                Type listType = typeof(List<>).MakeGenericType(elementType);
                IList list = Activator.CreateInstance(listType) as IList;
                if (list == null) return false;

                foreach (string value in values) list.Add(ConvertValue(value, elementType));

                if (collectionType.IsAssignableFrom(listType))
                {
                    return TrySetMember(target, memberName, list);
                }

                if (!collectionType.IsAbstract && !collectionType.IsInterface
                    && typeof(IList).IsAssignableFrom(collectionType))
                {
                    IList concrete = Activator.CreateInstance(collectionType) as IList;
                    if (concrete == null) return false;
                    foreach (string value in values) concrete.Add(ConvertValue(value, elementType));
                    return TrySetMember(target, memberName, concrete);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[GRK-12] Could not assign datadisk collection '" + memberName + "': " + exception.Message);
            }
            return false;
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

            FieldInfo field = FindField(type, name);
            if (field == null && property != null)
            {
                field = FindBackingField(type, name);
            }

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

        private static object GetMember(object target, string name)
        {
            if (target == null) return null;
            Type type = target.GetType();
            PropertyInfo property = type.GetProperty(name, MemberFlags);
            if (property != null && property.GetIndexParameters().Length == 0)
            {
                try { return property.GetValue(target, null); } catch { }
            }

            FieldInfo field = FindField(type, name);
            if (field != null)
            {
                try { return field.GetValue(target); } catch { }
            }
            return null;
        }

        private static FieldInfo FindField(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(name, MemberFlags | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        private static FieldInfo FindBackingField(Type type, string propertyName)
        {
            string backingFieldName = "<" + propertyName + ">k__BackingField";
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(backingFieldName, MemberFlags | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

        private static object ShallowClone(object source)
        {
            if (source == null) return null;
            MethodInfo clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
            return clone.Invoke(source, null);
        }

        private static object ConvertValue(object value, Type destinationType)
        {
            if (value == null) return null;
            Type actualType = Nullable.GetUnderlyingType(destinationType) ?? destinationType;
            if (actualType.IsInstanceOfType(value)) return value;
            if (actualType.IsEnum) return Enum.Parse(actualType, value.ToString(), true);
            return Convert.ChangeType(value, actualType);
        }
    }
}
