using System;
using System.Collections.Generic;
using HarmonyLib;

namespace PlanetGauge
{
    /// <summary>
    /// Removes PlanetGauge from the dependency check while preserving any other missing mods.
    /// </summary>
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

            // Re-enter the original check with PlanetGauge removed. This lets other
            // dependency patches and the game's own behavior process the remaining IDs.
            __result = RDEditorUtils.CheckModsDependency(remainingMods.ToArray());
            return false;
        }
    }
}
