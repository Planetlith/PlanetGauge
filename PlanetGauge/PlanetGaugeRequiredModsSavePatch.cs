using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;

namespace PlanetGauge
{
    /// 저장 시 requiredMods 갱신 / PG 이벤트가 있으면 추가, 없으면 제거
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
            UpdateRequirement(__instance);
        }

        internal static void UpdateRequirement(scnEditor editor)
        {
            try
            {
                if (editor == null || editor.levelData == null)
                {
                    return;
                }

                // 게임은 최상위 requiredMods를 LevelData.levelSettings.data로 읽음
                ADOFAI.LevelEvent settings = editor.levelData.levelSettings;
                if (settings == null)
                {
                    if (Main.Logger != null)
                    {
                        Main.Logger.Log("requiredMods를 갱신하지 못했습니다: 레벨 levelSettings가 없습니다.");
                    }
                    return;
                }

                // GetData()로는 이 키가 보이지 않아 LevelEvent.Get 사용
                object existing = settings.Get<object>(RequiredModsKey, null);
                if (ContainsPlanetGaugeEvent(editor.levelData))
                {
                    settings[RequiredModsKey] = AddMod(existing);
                }
                else
                {
                    object[] remaining;
                    if (TryRemoveMod(existing, out remaining))
                    {
                        settings[RequiredModsKey] = remaining;
                    }
                }
            }
            catch (Exception exception)
            {
                Main.LogException("requiredMods의 PlanetGauge 항목을 갱신하지 못했습니다.", exception);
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

            // 게임이 레벨을 열 때 object 배열로 검사함
            return mods.ToArray();
        }

        /// PG 항목이 없으면 false / 다른 모드는 유지
        private static bool TryRemoveMod(object existing, out object[] remaining)
        {
            remaining = null;
            string existingString = existing as string;
            IEnumerable values = existingString != null
                ? new object[] { existingString }
                : existing as IEnumerable;
            if (values == null)
            {
                return false;
            }

            List<object> mods = new List<object>();
            bool removed = false;
            foreach (object value in values)
            {
                if (string.Equals(
                    Convert.ToString(value),
                    PlanetGaugeModId,
                    StringComparison.OrdinalIgnoreCase))
                {
                    removed = true;
                }
                else
                {
                    mods.Add(value);
                }
            }

            if (removed)
            {
                remaining = mods.ToArray();
            }
            return removed;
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
            PlanetGaugeRequiredModsSavePatch.UpdateRequirement(__instance);
        }
    }
}
