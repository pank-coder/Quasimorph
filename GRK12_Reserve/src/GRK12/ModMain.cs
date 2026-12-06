using System;
using HarmonyLib;
using MGSC;
using UnityEngine;

namespace GRK12_Reserve
{
    public static class ModMain
    {
        private static string _localizationCache;

        [Hook(ModHookType.BeforeBootstrap)]
        public static void BeforeBootstrap(IModContext context)
        {
            DiagnosticReporter.Initialize();
            DiagnosticReporter.Mark("BeforeBootstrap", "Harmony patch installation starting.");
            try
            {
                new Harmony("grk12.reserve").PatchAll(typeof(ModMain).Assembly);
                DiagnosticReporter.Mark("HarmonyPatches", "PatchAll completed.");
                Debug.Log("[GRK-12] Harmony patches installed.");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Harmony patch installation failed: " + exception);
                try { DiagnosticReporter.Mark("HarmonyPatchesFailed", exception.ToString()); } catch { }
            }
        }

        [Hook(ModHookType.AfterConfigsLoaded)]
        public static void AfterConfigsLoaded(IModContext context)
        {
            // Faction and alliance records must exist before the game finishes building
            // its runtime faction state. Item records are still incomplete here, so
            // weapons, the tech chip and reward tables remain deferred to AfterBootstrap.
            DiagnosticReporter.Mark("AfterConfigsLoaded", "Configuration stage complete; registering faction core before runtime bootstrap.");
            Debug.Log("[GRK-12] Configuration loaded; registering the GRK-12 faction core before runtime initialization.");
            RunBootstrapStage("early faction and alliance registration", FactionRegistrar.RegisterFactionCoreEarly);
        }

        [Hook(ModHookType.AfterBootstrap)]
        public static void AfterBootstrap(IModContext context)
        {
            DiagnosticReporter.Mark("AfterBootstrap", "Vanilla registries are available; registering content in isolated stages.");
            Debug.Log("[GRK-12] Registering Reserve Complex content after vanilla bootstrap.");

            // Each stage is isolated: an atlas, weapon or tech-chip failure must not
            // abort faction registration. The faction and station remain independently loadable.
            RunBootstrapStage("weapon arsenal", delegate
            {
                WeaponRegistrar.RegisterAll(context.ModContentPath);
            });

            RunBootstrapStage("company tech chip", delegate
            {
                bool chipRegistered = TechnologyRegistrar.RegisterCompanyTechChip();
                DiagnosticReporter.Mark("TechChipRegistration", "success=" + chipRegistered);
            });

            RunBootstrapStage("faction and Mars surface station", delegate
            {
                FactionRegistrar.RegisterFactionAndMarsStation(context.ModContentPath);
            });

            RunBootstrapStage("post-bootstrap diagnostics", DiagnosticReporter.CheckAfterBootstrap);
        }

        private static void RunBootstrapStage(string stageName, Action action)
        {
            try
            {
                DiagnosticReporter.Mark("BootstrapStage", "starting " + stageName);
                action();
                Debug.Log("[GRK-12] Bootstrap stage completed: " + stageName + ".");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Bootstrap stage failed (" + stageName + "): " + exception);
                try
                {
                    DiagnosticReporter.Mark("BootstrapStageFailed",
                        stageName + " | " + exception.GetType().Name + ": " + exception.Message);
                }
                catch
                {
                    // Logging failure must never stop unrelated mod registration stages.
                }
            }
        }

        [Hook(ModHookType.MainMenuStarted)]
        public static void MainMenuStarted(IModContext context)
        {
            try
            {
                bool factionExists = Data.Factions.GetRecord(FactionRegistrar.FactionId) != null;
                bool allianceExists = Data.Alliances.GetRecord(FactionRegistrar.AllianceId) != null;
                bool portraitExists = Data.Portraits.GetRecord("faction_" + FactionRegistrar.FactionId) != null;
                bool factionDescriptorExists =
                    Data.Descriptors["factions"].GetDescriptor(FactionRegistrar.FactionId) != null;

                DiagnosticReporter.Mark("MainMenuStarted",
                    "factionExists=" + factionExists
                    + "; allianceExists=" + allianceExists
                    + "; portraitExists=" + portraitExists
                    + "; factionDescriptorExists=" + factionDescriptorExists + ".");
                Debug.Log("[GRK-12] Main menu registry check: faction=" + factionExists
                    + ", alliance=" + allianceExists + ", portrait=" + portraitExists + ".");
                DiagnosticReporter.CheckFactionUiDiscovery();
            }
            catch (Exception exception)
            {
                Debug.LogError("[GRK-12] Main menu faction registry check failed: " + exception);
                try { DiagnosticReporter.Mark("MainMenuStartedFailed", exception.ToString()); } catch { }
            }
        }

        [Hook(ModHookType.ResourcesLoad)]
        public static UnityEngine.Object LoadResource(string path)
        {
            if (path != "localization")
            {
                return null;
            }

            if (_localizationCache == null)
            {
                TextAsset original = Resources.Load<TextAsset>("localization");
                if (original == null)
                {
                    Debug.LogWarning("[GRK-12] Base localization resource was not found; custom item names were not appended.");
                    return null;
                }

                _localizationCache = original.text + BuildLocalizationRows();
            }

            return new TextAsset(_localizationCache);
        }

        private static string BuildLocalizationRows()
        {
            // Language column order follows the Quasimorph Mod Tool template:
            // EnglishUS, Russian, German, French, Spanish, Polish, Turkish,
            // BrazilianPortugal, Korean, Japanese, ChineseSimp.
            return "\n" +
                LocalizationRow("grk12_aks74u", "AKS-74U", "АКС-74У", "Compact Soviet assault carbine", "Компактный автомат охраны комплекса") +
                LocalizationRow("grk12_pm", "PM", "ПМ", "Soviet service pistol", "Советский служебный пистолет") +
                LocalizationRow("grk12_aps", "APS", "АПС", "Soviet automatic pistol", "Советский автоматический пистолет") +
                LocalizationRow("grk12_ak74", "AK-74", "АК-74", "Soviet assault rifle", "Советский автомат") +
                LocalizationRow("grk12_rpk74", "RPK-74", "РПК-74", "Soviet light machine gun", "Советский ручной пулемёт") +
                LocalizationRow("grk12_pkm", "PKM", "ПКМ", "Soviet general-purpose machine gun", "Советский единый пулемёт") +
                LocalizationRow("grk12_svd", "SVD", "СВД", "Dragunov designated marksman rifle", "Снайперская винтовка Драгунова") +
                LocalizationRow("grk12_vss", "VSS Vintorez", "ВСС «Винторез»", "Integrally suppressed marksman rifle", "Бесшумная снайперская винтовка") +
                LocalizationRow("grk12_asval", "AS Val", "АС «Вал»", "Suppressed Soviet assault rifle", "Бесшумный автомат") +
                LocalizationRow("grk12_bizon", "PP-19 Bizon", "ПП-19 «Бизон»", "Soviet submachine gun", "Советский пистолет-пулемёт") +
                LocalizationRow("grk12_ks23", "KS-23", "КС-23", "Large-caliber special-purpose shotgun", "Крупнокалиберный специальный карабин") +
                LocalizationRow("grk12_groza", "OTs-14 Groza", "ОЦ-14 «Гроза»", "Soviet bullpup assault rifle", "Советский автомат компоновки булл-пап") +
                LocalizationRow("grk12_rpg6", "RPG-6", "РПГ-6", "GRK-12 launcher prototype using a vanilla rocket launcher model", "Пусковая установка комплекса на базе штатной модели гранатомёта") +
                LocalizationRow("grk12_reserve_chip", "GRK-12 Corporate Tech Chip", "Техчип ГРК-12", "Corporate technology blueprint for GRK-12 equipment", "Корпоративный техчип для разблокировки вооружения ГРК-12");
        }

        private static string LocalizationRow(string id, string englishName, string russianName, string englishDesc, string russianDesc)
        {
            return "item." + id + ".name\t" + englishName + "\t" + russianName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\t" + englishName + "\n" +
                "item." + id + ".shortdesc\t" + englishDesc + "\t" + russianDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\t" + englishDesc + "\n";
        }
    }
}
