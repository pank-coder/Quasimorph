using System;
using HarmonyLib;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    public static class ModMain
    {
        [Hook(ModHookType.BeforeBootstrap)]
        public static void BeforeBootstrap(IModContext context)
        {
            try
            {
                new Harmony("grk12.reserve").PatchAll(typeof(ModMain).Assembly);
                Debug.Log("[GRK-12] Isolation mode: faction config patch installed; optional systems are disabled.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Could not install faction config patch: " + exception);
            }
        }

        [Hook(ModHookType.AfterConfigsLoaded)]
        public static void AfterConfigsLoaded(IModContext context)
        {
            RegisterFactionAtStage("AfterConfigsLoaded");
        }

        [Hook(ModHookType.AfterBootstrap)]
        public static void AfterBootstrap(IModContext context)
        {
            // Re-run the same idempotent core registration after bootstrap in case
            // the game's bootstrap replaced or rebuilt its config registries.
            RegisterFactionAtStage("AfterBootstrap");
        }

        [Hook(ModHookType.MainMenuStarted)]
        public static void MainMenuStarted(IModContext context)
        {
            try
            {
                FactionRecord record = Data.Factions.GetRecord(FactionRegistrar.FactionId);
                bool descriptorExists =
                    Data.Descriptors["factions"].GetDescriptor(FactionRegistrar.FactionId) != null;
                bool allianceExists = record != null
                    && !string.IsNullOrEmpty(record.AllianceType)
                    && Data.Alliances.GetRecord(record.AllianceType) != null;

                Debug.Log("[GRK-12] MAIN MENU CHECK: faction="
                    + (record != null)
                    + "; enabled=" + (record != null && record.Enabled)
                    + "; descriptor=" + descriptorExists
                    + "; alliance=" + allianceExists
                    + "; allianceId=" + (record == null ? "<missing>" : record.AllianceType)
                    + ".");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Main menu faction check failed: " + exception);
            }
        }

        private static void RegisterFactionAtStage(string stage)
        {
            try
            {
                FactionRegistrar.RegisterFactionCore();
                Debug.Log("[GRK-12] Minimal faction registration completed at " + stage + ".");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Minimal faction registration failed at " + stage + ": " + exception);
            }
        }
    }
}
