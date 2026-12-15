using System;
using System.Collections.Generic;
using HarmonyLib;

namespace PlanetGauge
{
    /// 의존성 검사에서 PlanetGauge만 제외 / 다른 누락 모드는 유지
    [HarmonyPatch(typeof(RDEditorUtils), nameof(RDEditorUtils.CheckModsDependency), typeof(object[]))]
    internal static class PlanetGaugeRequiredModsDependencyPatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.RequiredMods;
        }

        [HarmonyPrefix]
        private static bool Prefix(object[] mods, ref bool __result)
        {
            if (!Main.IsEnabled || mods == null)
            {
                return true;
            }

            bool containsPlanetGauge = false;
            foreach (object mod in mods)
            {
                if (string.Equals(
                    mod as string,
                    Main.ModId,
                    StringComparison.OrdinalIgnoreCase))
                {
                    containsPlanetGauge = true;
                    break;
                }
            }

            if (!containsPlanetGauge)
            {
                return true;
            }

            List<object> remainingMods = new List<object>(mods.Length);
            foreach (object mod in mods)
            {
                if (!string.Equals(
                    mod as string,
                    Main.ModId,
                    StringComparison.OrdinalIgnoreCase))
                {
                    remainingMods.Add(mod);
                }
            }

            // PG를 뺀 목록으로 원본을 다시 호출해 나머지 모드는 정상 검사
            __result = RDEditorUtils.CheckModsDependency(remainingMods.ToArray());
            return false;
        }
    }
}
