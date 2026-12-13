using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;

namespace PlanetGauge
{
    /// <summary>
    /// Marks custom levels that contain PlanetGauge events as requiring the mod.
    /// </summary>
    [HarmonyPatch(typeof(scnEditor), nameof(scnEditor.SaveLevel))]
    internal static class PlanetGaugeRequiredModsSavePatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.RequiredMods;
        }

        private const string RequiredModsKey = "requiredMods";
        private const string PlanetGaugeModId = "PlanetGauge";

        [HarmonyPrefix]
        private static void SaveLevelPrefix(scnEditor __instance)
        {
            AddRequirementIfNeeded(__instance);
        }

        internal static void AddRequirementIfNeeded(scnEditor editor)
        {
            try
            {
                if (editor == null || editor.levelData == null
                    || !ContainsPlanetGaugeEvent(editor.levelData))
                {
                    return;
                }

                // The game decodes the root requiredMods key into LevelData.levelSettings.data.
                ADOFAI.LevelEvent settings = editor.levelData.levelSettings;
                if (settings == null)
                {
                    if (Main.Logger != null)
                    {
                        Main.Logger.Log("requiredMods를 추가하지 못했습니다: 레벨 levelSettings가 없습니다.");
                    }
                    return;
                }

                // Use LevelEvent.Get because GetData() does not expose this global
                // requirement key in the same way the game checks and serializes it.
                object existing = settings.Get<object>(RequiredModsKey, null);
                settings[RequiredModsKey] = AddMod(existing);
            }
            catch (Exception exception)
            {
                Main.LogException("requiredMods에 PlanetGauge를 추가하지 못했습니다.", exception);
            }
        }

        private static bool ContainsPlanetGaugeEvent(ADOFAI.LevelData levelData)
        {
            return ContainsPlanetGaugeEvent(levelData.levelEvents)
                || ContainsPlanetGaugeEvent(levelData.decorations);
        }

        private static bool ContainsPlanetGaugeEvent(IEnumerable<ADOFAI.LevelEvent> events)
        {
            if (events == null)
            {
                return false;
            }

            foreach (ADOFAI.LevelEvent levelEvent in events)
            {
                if (levelEvent == null)
                {
                    continue;
                }

                if (PlanetGaugeEventCatalog.FindByType(levelEvent.eventType) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static object[] AddMod(object existing)
        {
            List<object> mods = new List<object>();
            bool alreadyPresent = false;

            string existingString = existing as string;
            if (existingString != null)
            {
                mods.Add(existingString);
                alreadyPresent = string.Equals(
                    existingString,
                    PlanetGaugeModId,
                    StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                IEnumerable values = existing as IEnumerable;
                if (values != null)
                {
                    foreach (object value in values)
                    {
                        if (string.Equals(
                            Convert.ToString(value),
                            PlanetGaugeModId,
                            StringComparison.OrdinalIgnoreCase))
                        {
                            alreadyPresent = true;
                        }

                        mods.Add(value);
                    }
                }
            }

            if (!alreadyPresent)
            {
                mods.Add(PlanetGaugeModId);
            }

            // ADOFAI checks this setting as an object array when it opens a level.
            return mods.ToArray();
        }
    }

    [HarmonyPatch(typeof(scnEditor), nameof(scnEditor.SaveLevelAs))]
    internal static class PlanetGaugeRequiredModsSaveAsPatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.RequiredMods;
        }

        [HarmonyPrefix]
        private static void SaveLevelAsPrefix(scnEditor __instance)
        {
            PlanetGaugeRequiredModsSavePatch.AddRequirementIfNeeded(__instance);
        }
    }
}
