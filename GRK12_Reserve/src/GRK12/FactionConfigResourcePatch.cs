using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    /// <summary>
    /// Injects the GRK-12 faction into config_factions before the game parses its faction
    /// collection. A Harmony postfix is used instead of the first-answer-wins ResourcesLoad
    /// hook so this rewrite composes with other mods that also rewrite config resources.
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
                    m.Name == "Load" &&
                    !m.IsGenericMethod &&
                    m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType == typeof(string));

            if (method == null)
                throw new MissingMethodException(typeof(CustomResources).FullName, "Load(string)");

            return method;
        }

        [HarmonyPostfix]
        private static void Postfix(string path, ref UnityEngine.Object __result)
        {
            if (!IsFactionConfigPath(path) || __result == null)
                return;

            try
            {
                TextAsset source = __result as TextAsset;
                if (source == null)
                {
                    Debug.LogWarning("[GRK-12] Faction config resource '" + path
                        + "' was not a TextAsset; leaving the original resource unchanged.");
                    return;
                }

                string rewritten = FactionConfigRewriter.Rewrite(source.text);
                if (string.Equals(rewritten, source.text, StringComparison.Ordinal))
                {
                    if (!_loggedAlreadyPresent)
                    {
                        _loggedAlreadyPresent = true;
                        Debug.Log("[GRK-12] Faction config already contains '" + FactionRegistrar.FactionId + "'.");
                    }
                    return;
                }

                var replacement = new TextAsset(rewritten);
                replacement.name = source.name;
                __result = replacement;

                if (!_loggedRewrite)
                {
                    _loggedRewrite = true;
                    Debug.Log("[GRK-12] Injected '" + FactionRegistrar.FactionId
                        + "' into " + path + " before ConfigLoader builds runtime faction state.");
                }
            }
            catch (Exception exception)
            {
                // Resource loading is a startup-critical path. Keep the stock/other-mod
                // resource intact if the table format differs in a future game version.
                Debug.LogError("[GRK-12] Could not inject faction into '" + path
                    + "'; preserving the resource supplied by the game/other mods. " + exception);
            }
        }

        private static bool IsFactionConfigPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;

            string normalized = path.Replace('\\', '/');
            int slash = normalized.LastIndexOf('/');
            string fileName = slash >= 0 ? normalized.Substring(slash + 1) : normalized;

            return string.Equals(fileName, "config_factions", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "factions", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "config_factions.txt", StringComparison.OrdinalIgnoreCase)
                || string.Equals(fileName, "factions.txt", StringComparison.OrdinalIgnoreCase);
        }
    }
}
