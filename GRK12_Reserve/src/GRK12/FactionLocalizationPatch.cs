using System;
using System.Collections.Generic;
using HarmonyLib;
using MGSC;

namespace GRK12_Reserve
{
    [HarmonyPatch(typeof(Localization))]
    internal static class FactionLocalizationPatch
    {
        [HarmonyPatch("LoadDB")]
        [HarmonyPostfix]
        private static void LoadDBPostfix(Dictionary<Localization.Lang, Dictionary<string, string>> ___db)
        {
            if (___db == null)
                return;

            foreach (Localization.Lang language in Enum.GetValues(typeof(Localization.Lang)))
            {
                Dictionary<string, string> strings;
                if (!___db.TryGetValue(language, out strings) || strings == null)
                    continue;

                bool russian = language == Localization.Lang.Russian;

                strings["faction.grk12_reserve.name"] = russian
                    ? "ГРК-12 «РЕЗЕРВ»"
                    : "GRK-12 Reserve Complex";
                strings["faction.grk12_reserve.shortdesc"] = russian
                    ? "Изолированный военно-промышленный комплекс на Марсе. Руководство продолжает исполнять директивы, несмотря на потерю связи с центром."
                    : "An isolated military-industrial complex on Mars. Its administration continues to enforce old directives after contact with central command was lost.";
                strings["faction.grk12_reserve.desc"] = russian
                    ? "Государственный резервный комплекс №12 был создан для хранения вооружений, ремонта техники и обеспечения автономности марсианских объектов. После катастрофы связь с центральным командованием оборвалась. Руководство ввело режим особого положения, а старые производственные планы стали единственным законом. Охрана продолжает патрулировать пустые коридоры, инженеры обслуживают оборудование, а каждый ресурс проходит строгий учёт. Никто уже не знает, кто отдаёт приказы и кому они предназначены."
                    : "State Reserve Complex No. 12 was built to store weapons, repair equipment and keep Mars facilities self-sufficient. After the catastrophe, contact with central command was lost. The administration declared an emergency regime, and old production plans became the only law. Guards still patrol empty corridors, engineers maintain failing machinery, and every resource is accounted for. No one remembers who issues the orders or who is meant to receive them.";

                strings["station.grk12_mars_pole.name"] = russian
                    ? "Наземный узел снабжения №12 «Полюс»"
                    : "Surface Supply Node No. 12 'Pole'";
                strings["station.grk12_mars_pole.shortname"] = russian
                    ? "ПОЛЮС-12"
                    : "POLE-12";
                strings["station.grk12_mars_pole.type"] = russian
                    ? "Наземная военная база"
                    : "Surface military outpost";
            }
        }
    }
}
