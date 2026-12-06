using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// Passive diagnostics for GRK-12 registration and runtime exceptions.
    /// Writes to Application.persistentDataPath/GRK12_Diagnostic.log.
    /// It deliberately does not mutate game records or patch unknown UI methods.
    /// </summary>
    internal static class DiagnosticReporter
    {
        private static readonly object Sync = new object();
        private static bool _initialized;
        private static bool _factionUiSurfaceLogged;
        private static string _logPath;

        private static readonly string[] WeaponIds =
        {
            "grk12_pm", "grk12_aps", "grk12_aks74u", "grk12_ak74",
            "grk12_bizon", "grk12_rpk74", "grk12_asval", "grk12_ks23",
            "grk12_pkm", "grk12_svd", "grk12_vss", "grk12_groza", "grk12_rpg6"
        };

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.IgnoreCase;

        internal static string LogPath
        {
            get
            {
                if (string.IsNullOrEmpty(_logPath))
                    _logPath = Path.Combine(Application.persistentDataPath, "GRK12_Diagnostic.log");
                return _logPath;
            }
        }

        internal static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            Application.logMessageReceived += OnUnityLog;
            Write("============================================================");
            Write("GRK-12 DIAGNOSTIC SESSION START");
            Write("UTC: " + DateTime.UtcNow.ToString("O"));
            Write("Unity: " + Application.unityVersion);
            Write("Platform: " + Application.platform);
            Write("PersistentDataPath: " + Application.persistentDataPath);
            Write("Assembly: " + typeof(DiagnosticReporter).Assembly.FullName);
            Write("============================================================");
        }

        internal static void CheckAfterBootstrap()
        {
            Initialize();
            Section("POST-BOOTSTRAP REGISTRY CHECK");
            CheckRecord("Faction", FactionRegistrar.FactionId, () => Data.Factions.GetRecord(FactionRegistrar.FactionId));
            CheckRegistryEnumeration("Faction", Data.Factions, FactionRegistrar.FactionId);
            object factionRecord = SafeGet(() => Data.Factions.GetRecord(FactionRegistrar.FactionId));
            if (factionRecord != null)
            {
                DumpMember(factionRecord, "Enabled");
                DumpMember(factionRecord, "FactionType");
                DumpMember(factionRecord, "AllianceType");
                DumpMember(factionRecord, "InitialPower");
                DumpMember(factionRecord, "InitialTechLevel");
                DumpMember(factionRecord, "SpawnMissionChance");
                DumpMember(factionRecord, "GuardCreatureId");
                DumpMember(factionRecord, "CEOGuardCreatureId");
                DumpMember(factionRecord, "AgentCreatureId");
                DumpMember(factionRecord, "CeoMobClassId");
                DumpMember(factionRecord, "ItemDropCategories");
                DumpMember(factionRecord, "CanBeCaptured");
                DumpMember(factionRecord, "CanBeTraded");
                DumpMember(factionRecord, "ContentDescriptor");
                CheckObject("Faction ContentDescriptor payload", GetMember(factionRecord, "ContentDescriptor"));
                string allianceLink = GetMember(factionRecord, "AllianceType") as string;
                Write("[INFO] Faction alliance link: " + (allianceLink ?? "<null>"));
                if (!string.Equals(allianceLink, FactionRegistrar.AllianceId, StringComparison.Ordinal))
                    Write("[FAIL] Faction alliance link does not match the GRK-12 alliance.");
            }
            CheckDescriptor("factions", FactionRegistrar.FactionId);

            object allianceRecord = SafeGet(() => Data.Alliances.GetRecord(FactionRegistrar.AllianceId));
            CheckRecord("Alliance", FactionRegistrar.AllianceId, () => Data.Alliances.GetRecord(FactionRegistrar.AllianceId));
            CheckRegistryEnumeration("Alliance", Data.Alliances, FactionRegistrar.AllianceId);
            if (allianceRecord != null)
                CheckObject("Alliance ContentDescriptor payload", GetMember(allianceRecord, "ContentDescriptor"));
            CheckDescriptor("alliances", FactionRegistrar.AllianceId);

            object portraitRecord = SafeGet(() => Data.Portraits.GetRecord("faction_" + FactionRegistrar.FactionId));
            CheckRecord("Faction portrait", "faction_" + FactionRegistrar.FactionId,
                () => Data.Portraits.GetRecord("faction_" + FactionRegistrar.FactionId));
            if (portraitRecord != null)
                CheckObject("Portrait ContentDescriptor payload", GetMember(portraitRecord, "ContentDescriptor"));
            CheckDescriptor("portraits", "faction_" + FactionRegistrar.FactionId);
            CheckRecord("Station", FactionRegistrar.StationId, () => Data.Stations.GetRecord(FactionRegistrar.StationId));
            CheckAnyDescriptor("Station", FactionRegistrar.StationId);
            CheckRecord("Tech chip root item", TechnologyRegistrar.CompanyChipId, () => Data.Items.GetRecord(TechnologyRegistrar.CompanyChipId));

            object chipRoot = SafeGet(() => Data.Items.GetRecord(TechnologyRegistrar.CompanyChipId));
            object chipPart = FindNestedRecord(chipRoot, "DatadiskRecord");
            CheckObject("Tech chip DatadiskRecord", chipPart);
            if (chipPart != null)
            {
                DumpMember(chipPart, "Id");
                DumpMember(chipPart, "Categories");
                DumpMember(chipPart, "TechLevel");
                DumpMember(chipPart, "UnlockType");
                DumpMember(chipPart, "UnlockIds");
                CheckCollectionContains(chipPart, "Categories", FactionRegistrar.FactionId);
                foreach (string id in WeaponIds)
                    CheckCollectionContains(chipPart, "UnlockIds", id);
            }

            CheckDescriptor("datadisks", TechnologyRegistrar.CompanyChipId);
            DumpAvailableWeapons();
            foreach (string id in WeaponIds)
            {
                CheckRecord("Weapon", id, () => WeaponRegistrar.FindWeaponRecord(id));
                CheckDescriptor("rangeweapons", id);
            }

            Section("CHECK COMPLETE");
            Write("If the Technology screen is still blank, reproduce it now and close the game.");
            Write("Unity Error/Exception messages after this point are captured below.");
            Write("Log file: " + LogPath);
        }

        internal static void Mark(string eventName, string details)
        {
            Initialize();
            Write("[EVENT] " + eventName + " | " + details);
        }

        private static void OnUnityLog(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            if (condition != null && condition.StartsWith("[GRK12-DIAG]", StringComparison.Ordinal))
                return;

            Write("[UNITY " + type + "] " + condition);
            if (!string.IsNullOrEmpty(stackTrace))
                Write(stackTrace);
        }

        private static void DumpAvailableWeapons()
        {
            Section("AVAILABLE BASE-GAME WEAPON RECORDS");
            try
            {
                int count = 0;
                foreach (BasePickupItemRecord root in Data.Items.Records)
                {
                    if (root == null) continue;
                    DumpWeaponCandidate(root, ref count);

                    CompositeItemRecord composite = root as CompositeItemRecord;
                    if (composite == null || composite.Records == null) continue;
                    foreach (BasePickupItemRecord child in composite.Records)
                    {
                        if (child != null) DumpWeaponCandidate(child, ref count);
                    }
                }
                Write("[INFO] Weapon-like records listed: " + count);
            }
            catch (Exception ex)
            {
                Write("[FAIL] Could not enumerate base-game weapon records: " + ex);
            }
        }

        private static void DumpWeaponCandidate(BasePickupItemRecord record, ref int count)
        {
            object itemClass = GetMember(record, "ItemClass");
            bool looksLikeWeapon = record.GetType().Name.IndexOf("WeaponRecord", StringComparison.OrdinalIgnoreCase) >= 0
                || (itemClass != null && string.Equals(itemClass.ToString(), "Weapon", StringComparison.OrdinalIgnoreCase));
            if (!looksLikeWeapon) return;

            count++;
            object descriptor = GetMember(record, "ItemDesc") ?? GetMember(record, "ContentDescriptor");
            Write("[WEAPON] Id=" + record.Id
                + " | Type=" + record.GetType().FullName
                + " | ItemClass=" + (itemClass == null ? "<null>" : itemClass.ToString())
                + " | DescriptorType=" + (descriptor == null ? "<null>" : descriptor.GetType().FullName));
        }

        private static void CheckRecord(string label, string id, Func<object> getter)
        {
            object value = SafeGet(getter);
            CheckObject(label + " [" + id + "]", value);
            if (value != null)
            {
                DumpMember(value, "Id");
                Write("  RuntimeType: " + value.GetType().FullName);
            }
        }

        internal static void CheckFactionUiDiscovery()
        {
            if (_factionUiSurfaceLogged) return;
            _factionUiSurfaceLogged = true;

            Section("FACTION UI DISCOVERY");
            object factionRecord = SafeGet(() => Data.Factions.GetRecord(FactionRegistrar.FactionId));
            CheckRegistryEnumeration("Faction at main menu", Data.Factions, FactionRegistrar.FactionId);
            if (factionRecord != null)
            {
                DumpMember(factionRecord, "Enabled");
                DumpMember(factionRecord, "FactionType");
                DumpMember(factionRecord, "AllianceType");
                DumpMember(factionRecord, "CEOGuardCreatureId");
                DumpMember(factionRecord, "ContentDescriptor");
            }

            Assembly gameAssembly = typeof(FactionRecord).Assembly;
            Type screenType = gameAssembly.GetType("MGSC.FactionsScreen", false);
            DumpRelevantTypeSurface(screenType);
            DumpRelevantTypeSurface(gameAssembly.GetType("MGSC.Faction", false));
            DumpRelevantTypeSurface(gameAssembly.GetType("MGSC.Factions", false));
            DumpRelevantTypeSurface(typeof(Data));
            DumpFactionScreenInstances(screenType);
        }

        private static void DumpFactionScreenInstances(Type screenType)
        {
            if (screenType == null) return;

            UnityEngine.Object[] screens;
            try
            {
                screens = Resources.FindObjectsOfTypeAll(screenType);
            }
            catch (Exception exception)
            {
                Write("[FAIL] Could not enumerate FactionsScreen instances: " + exception);
                return;
            }

            Write("[INFO] FactionsScreen instances found: " + screens.Length);
            int index = 0;
            foreach (UnityEngine.Object screen in screens)
            {
                if (screen == null) continue;

                Component component = screen as Component;
                GameObject gameObject = component == null ? null : component.gameObject;
                string sceneName = gameObject == null
                    ? "<not a scene component>"
                    : (gameObject.scene.IsValid() ? gameObject.scene.name : "<asset/prefab>");
                string active = gameObject == null
                    ? "<unknown>"
                    : gameObject.activeInHierarchy.ToString();
                Write("[SCREEN " + index++ + "] name=" + screen.name
                    + "; scene=" + sceneName + "; activeInHierarchy=" + active + ".");

                object factions = GetMember(screen, "_factions");
                DumpRuntimeObject(factions, "FactionsScreen._factions");

                object panels = GetMember(screen, "_factionsPanels");
                DumpRuntimeValue(panels, "FactionsScreen._factionsPanels");

                object selected = GetMember(screen, "_selectedFaction");
                DumpRuntimeObject(selected, "FactionsScreen._selectedFaction");
            }
        }

        private static void DumpRuntimeObject(object target, string label)
        {
            if (target == null)
            {
                Write("[INFO] " + label + " is null or inaccessible.");
                return;
            }

            Write("[RUNTIME] " + label + " type=" + target.GetType().FullName);
            DumpRelevantTypeSurface(target.GetType());
            if (target is IEnumerable && !(target is string))
                DumpRuntimeValue(target, label + " (self enumeration)");

            for (Type current = target.GetType(); current != null; current = current.BaseType)
            {
                FieldInfo[] fields = current.GetFields(BindingFlags.Instance | BindingFlags.Public
                    | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (FieldInfo field in fields)
                {
                    string name = field.Name.ToLowerInvariant();
                    if (!(name.Contains("faction") || name.Contains("record")
                        || name.Contains("list") || name.Contains("dict")
                        || typeof(IEnumerable).IsAssignableFrom(field.FieldType))) continue;

                    object value = null;
                    try { value = field.GetValue(target); } catch { }
                    DumpRuntimeValue(value, label + "." + field.Name);
                }
            }
        }

        private static void DumpRuntimeValue(object value, string label)
        {
            if (value == null)
            {
                Write("[RUNTIME] " + label + " = <null>");
                return;
            }

            if (value is string || !(value is IEnumerable))
            {
                Write("[RUNTIME] " + label + " = " + value.GetType().FullName + " (" + value + ")");
                return;
            }

            IDictionary dictionary = value as IDictionary;
            if (dictionary != null)
            {
                Write("[RUNTIME] " + label + " dictionary count=" + dictionary.Count);
                int shown = 0;
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (shown++ >= 40) break;
                    Write("  [ENTRY] key=" + entry.Key + "; " + DescribeRuntimeEntry(entry.Value));
                }
                return;
            }

            IEnumerable entries = value as IEnumerable;
            int count = 0;
            int logged = 0;
            foreach (object entry in entries)
            {
                count++;
                if (logged++ < 40)
                    Write("  [ENTRY] " + label + "[" + (count - 1) + "] " + DescribeRuntimeEntry(entry));
            }
            Write("[RUNTIME] " + label + " enumerable count=" + count
                + (count > 40 ? " (first 40 shown)" : string.Empty));
        }

        private static string DescribeRuntimeEntry(object entry)
        {
            if (entry == null) return "<null>";
            object id = GetMember(entry, "Id");
            object record = GetMember(entry, "Record");
            if (id == null && record != null)
                id = GetMember(record, "Id");

            object key = GetMember(entry, "Key");
            object value = GetMember(entry, "Value");
            if (id == null && value != null)
            {
                object valueId = GetMember(value, "Id");
                object valueRecord = GetMember(value, "Record");
                if (valueId == null && valueRecord != null)
                    valueId = GetMember(valueRecord, "Id");
                if (valueId != null) id = valueId;
            }

            return entry.GetType().FullName
                + "; key=" + (key == null ? "<none>" : key.ToString())
                + "; id=" + (id == null ? "<none>" : id.ToString());
        }

        private static void CheckRegistryEnumeration(string label, object registry, string expectedId)
        {
            object records = GetMember(registry, "Records");
            IEnumerable entries = records as IEnumerable;
            if (entries == null)
            {
                Write("[INFO] " + label + " registry does not expose an enumerable Records member.");
                return;
            }

            int count = 0;
            bool found = false;
            foreach (object entry in entries)
            {
                if (entry == null) continue;
                count++;
                object id = GetMember(entry, "Id");
                if (id != null && string.Equals(id.ToString(), expectedId, StringComparison.OrdinalIgnoreCase))
                    found = true;
            }

            Write((found ? "[PASS] " : "[FAIL] ") + label + " Records enumeration "
                + (found ? "contains '" : "does not contain '") + expectedId
                + "' (enumerated " + count + " records).");
        }

        private static void DumpRelevantTypeSurface(Type type)
        {
            if (type == null) return;
            Write("[TYPE] " + type.FullName);

            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (FieldInfo field in fields)
            {
                string name = field.Name.ToLowerInvariant();
                if (name.Contains("faction") || name.Contains("alliance")
                    || name.Contains("record") || name.Contains("list"))
                    Write("  [FIELD] " + field.FieldType.Name + " " + field.Name);
            }

            PropertyInfo[] properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (PropertyInfo property in properties)
            {
                string name = property.Name.ToLowerInvariant();
                if (name.Contains("faction") || name.Contains("alliance")
                    || name.Contains("record") || name.Contains("list"))
                    Write("  [PROPERTY] " + property.PropertyType.Name + " " + property.Name);
            }

            MethodInfo[] methods = type.GetMethods(BindingFlags.Instance | BindingFlags.Static
                | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            int written = 0;
            foreach (MethodInfo method in methods)
            {
                string name = method.Name.ToLowerInvariant();
                if (!(name.Contains("faction") || name.Contains("initialize")
                    || name.Contains("configure") || name.Contains("refresh")
                    || name.Contains("populate") || name.Contains("build"))) continue;
                if (written++ >= 30) break;
                var parameters = new List<string>();
                foreach (ParameterInfo parameter in method.GetParameters())
                    parameters.Add(parameter.ParameterType.Name + " " + parameter.Name);
                Write("  [METHOD] " + method.ReturnType.Name + " " + method.Name
                    + "(" + string.Join(", ", parameters.ToArray()) + ")");
            }
        }

        private static void CheckAnyDescriptor(string label, string id)
        {
            try
            {
                IDictionary tables = Data.Descriptors as IDictionary;
                if (tables == null)
                {
                    Write("[INFO] Cannot enumerate descriptor tables while checking " + label + " '" + id + "'.");
                    return;
                }

                foreach (DictionaryEntry entry in tables)
                {
                    object table = entry.Value;
                    if (table == null) continue;
                    MethodInfo[] methods = table.GetType().GetMethods(Flags);
                    foreach (MethodInfo method in methods)
                    {
                        if (!string.Equals(method.Name, "GetDescriptor", StringComparison.OrdinalIgnoreCase)) continue;
                        ParameterInfo[] parameters = method.GetParameters();
                        if (parameters.Length != 1 || parameters[0].ParameterType != typeof(string)) continue;

                        object descriptor = method.Invoke(table, new object[] { id });
                        if (descriptor != null)
                        {
                            Write("[PASS] " + label + " descriptor " + entry.Key + "/" + id + " exists.");
                            Write("  RuntimeType: " + descriptor.GetType().FullName);
                            return;
                        }
                    }
                }

                Write("[FAIL] No descriptor table contains " + label + " descriptor '" + id + "'.");
            }
            catch (Exception exception)
            {
                Write("[FAIL] Could not search descriptor tables for " + label + " '" + id + "': " + exception);
            }
        }

        private static void CheckDescriptor(string tableName, string id)
        {
            try
            {
                object table = Data.Descriptors[tableName];
                if (table == null)
                {
                    Write("[FAIL] Descriptor table '" + tableName + "' is null.");
                    return;
                }

                MethodInfo method = table.GetType().GetMethod("GetDescriptor", Flags);
                if (method == null)
                {
                    Write("[FAIL] Descriptor table '" + tableName + "' has no GetDescriptor method.");
                    return;
                }

                object descriptor = method.Invoke(table, new object[] { id });
                CheckObject("Descriptor " + tableName + "/" + id, descriptor);
                if (descriptor != null)
                    Write("  RuntimeType: " + descriptor.GetType().FullName);
            }
            catch (Exception ex)
            {
                Write("[FAIL] Descriptor lookup " + tableName + "/" + id + ": " + ex);
            }
        }

        private static object FindNestedRecord(object root, string typeName)
        {
            if (root == null) return null;
            if (root.GetType().Name.IndexOf(typeName, StringComparison.OrdinalIgnoreCase) >= 0)
                return root;

            MethodInfo[] methods = root.GetType().GetMethods(Flags);
            foreach (MethodInfo method in methods)
            {
                if (method.Name != "GetRecord" || !method.IsGenericMethodDefinition) continue;
                try
                {
                    MethodInfo closed = method.MakeGenericMethod(typeof(DatadiskRecord));
                    object result = closed.Invoke(root, null);
                    if (result != null) return result;
                }
                catch { }
            }

            object records = GetMember(root, "Records");
            IEnumerable entries = records as IEnumerable;
            if (entries != null)
            {
                foreach (object entry in entries)
                    if (entry != null && entry.GetType().Name.IndexOf(typeName, StringComparison.OrdinalIgnoreCase) >= 0)
                        return entry;
            }
            return null;
        }

        private static void CheckCollectionContains(object target, string member, string expected)
        {
            object value = GetMember(target, member);
            IEnumerable entries = value as IEnumerable;
            if (entries == null)
            {
                Write("[FAIL] " + member + " is null or not enumerable; expected '" + expected + "'.");
                return;
            }

            foreach (object entry in entries)
                if (entry != null && string.Equals(entry.ToString(), expected, StringComparison.OrdinalIgnoreCase))
                {
                    Write("[PASS] " + member + " contains '" + expected + "'.");
                    return;
                }
            Write("[FAIL] " + member + " does not contain '" + expected + "'.");
        }

        private static void DumpMember(object target, string member)
        {
            object value = GetMember(target, member);
            if (value == null)
            {
                Write("  " + member + ": <null or inaccessible>");
                return;
            }

            IEnumerable entries = value as IEnumerable;
            if (entries != null && !(value is string))
            {
                var values = new List<string>();
                foreach (object entry in entries)
                    values.Add(entry == null ? "<null>" : entry.ToString());
                Write("  " + member + ": [" + string.Join(", ", values.ToArray()) + "]");
            }
            else
            {
                Write("  " + member + ": " + value);
            }
        }

        private static object GetMember(object target, string name)
        {
            if (target == null) return null;
            Type type = target.GetType();
            for (Type current = type; current != null; current = current.BaseType)
            {
                PropertyInfo property = current.GetProperty(name, Flags | BindingFlags.DeclaredOnly);
                if (property != null && property.GetIndexParameters().Length == 0)
                {
                    try { return property.GetValue(target, null); } catch { }
                }
                FieldInfo field = current.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (field != null)
                {
                    try { return field.GetValue(target); } catch { }
                }
            }
            return null;
        }

        private static object SafeGet(Func<object> getter)
        {
            try { return getter(); }
            catch (Exception ex)
            {
                Write("[FAIL] Registry access threw: " + ex);
                return null;
            }
        }

        private static void CheckObject(string label, object value)
        {
            Write((value == null ? "[FAIL] " : "[PASS] ") + label + (value == null ? " is missing." : " exists."));
        }

        private static void Section(string name)
        {
            Write("");
            Write("---- " + name + " ----");
        }

        private static void Write(string line)
        {
            try
            {
                lock (Sync)
                    File.AppendAllText(LogPath, DateTime.UtcNow.ToString("O") + " " + line + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[GRK12-DIAG] Could not write diagnostic log: " + ex.Message);
            }
        }
    }
}