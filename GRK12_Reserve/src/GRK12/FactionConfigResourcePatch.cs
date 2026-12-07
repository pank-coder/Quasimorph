using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// The only active Harmony patch in isolation mode. It clones the complete
    /// RealWare config row, avoiding empty values in unknown game-version columns.
    /// </summary>
    [HarmonyPatch]
    internal static class FactionConfigResourcePatch
    {
        private static bool _loggedRewrite;
        private static bool _loggedAlreadyPresent;

        public static MethodBase TargetMethod()
        {
            MethodInfo method = typeof(CustomResources)
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .SingleOrDefault(m =>
                    m.Name == "Load"
                    && !m.IsGenericMethod
                    && m.GetParameters().Length == 1
                    && m.GetParameters()[0].ParameterType == typeof(string));

            if (method == null)
                throw new MissingMethodException(typeof(CustomResources).FullName, "Load(string)");

            Debug.Log("[GRK-12] Faction config patch target: "
                + method.DeclaringType.FullName + "." + method.Name + "(string).");
            return method;
        }

        [HarmonyPostfix]
        private static void Postfix(string path, ref UnityEngine.Object __result)
        {
            if (string.IsNullOrEmpty(path))
                return;

            string normalized = path.Replace('\\', '/');
            string fileName = normalized.Substring(normalized.LastIndexOf('/') + 1);
            string baseName = fileName;
            int extension = baseName.LastIndexOf('.');
            if (extension > 0)
                baseName = baseName.Substring(0, extension);

            if (baseName.IndexOf("faction", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Debug.Log("[GRK-12] Faction-related resource load: path='" + path
                    + "'; resultType=" + (__result == null ? "<null>" : __result.GetType().FullName) + ".");
            }

            if (!IsFactionConfigName(baseName))
                return;

            if (__result == null)
            {
                Debug.LogWarning("[GRK-12] Faction config resource returned null: " + path);
                return;
            }

            TextAsset source = __result as TextAsset;
            if (source == null)
            {
                Debug.LogWarning("[GRK-12] Faction config is not a TextAsset: "
                    + path + "; type=" + __result.GetType().FullName + ".");
                return;
            }

            try
            {
                string rewritten = FactionConfigRewriter.Rewrite(source.text);
                if (string.Equals(rewritten, source.text, StringComparison.Ordinal))
                {
                    if (!_loggedAlreadyPresent)
                    {
                        _loggedAlreadyPresent = true;
                        Debug.Log("[GRK-12] Faction config already contains " + FactionRegistrar.FactionId + ".");
                    }
                    return;
                }

                TextAsset replacement = new TextAsset(rewritten);
                replacement.name = source.name;
                __result = replacement;

                if (!_loggedRewrite)
                {
                    _loggedRewrite = true;
                    Debug.Log("[GRK-12] Added " + FactionRegistrar.FactionId
                        + " by cloning the complete RealWare config row in '" + path + "'.");
                }
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Faction config rewrite failed; original resource retained: " + exception);
            }
        }

        private static bool IsFactionConfigName(string baseName)
        {
            return string.Equals(baseName, "config_factions", StringComparison.OrdinalIgnoreCase)
                || string.Equals(baseName, "factions", StringComparison.OrdinalIgnoreCase);
        }
    }
}
