using System;
using System.Collections.Generic;
using System.Reflection;
using ADOFAI;
using HarmonyLib;

namespace PlanetGauge
{
    [HarmonyPatch]
    internal static class PlanetGaugeParseEnumPatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.CustomEvents;
        }

        private static MethodBase TargetMethod()
        {
            return PlanetGaugeLevelEventRegistry.FindParseEnumMethod();
        }

        private static bool Prefix(string str, ref LevelEventType __result)
        {
            PlanetGaugeEventDescriptor descriptor = Main.IsEnabled
                ? PlanetGaugeEventCatalog.FindByName(str)
                : null;
            if (descriptor == null)
            {
                return true;
            }

            __result = descriptor.EventType;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class PlanetGaugeLevelEventConstructorPatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.CustomEvents;
        }

        private static MethodBase TargetMethod()
        {
            return PlanetGaugeLevelEventRegistry.FindLevelEventConstructor();
        }

        private static void Prefix(LevelEventType __1, ref LevelEventInfo __2)
        {
            if (!Main.IsEnabled || __2 != null)
            {
                return;
            }

            PlanetGaugeEventDescriptor descriptor = PlanetGaugeEventCatalog.FindByType(__1);
            if (descriptor != null)
            {
                __2 = descriptor.GetInfo();
            }
        }
    }

    [HarmonyPatch]
    internal static class PlanetGaugeLevelEventDecodePatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.CustomEvents;
        }

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(LevelEvent),
                nameof(LevelEvent.Decode),
                new[] { typeof(Dictionary<string, object>), typeof(string), typeof(bool) });
        }

        private static void Prefix(Dictionary<string, object> dict, ref string __1)
        {
            object eventType;
            if (!Main.IsEnabled || dict == null || !dict.TryGetValue("eventType", out eventType))
            {
                return;
            }

            // 숫자 문자열은 미정의 enum으로 파싱되어 등록한 숫자 키와 일치
            PlanetGaugeEventDescriptor descriptor =
                PlanetGaugeEventCatalog.FindByName(Convert.ToString(eventType));
            if (descriptor != null)
            {
                __1 = descriptor.NumericKey;
            }
        }
    }

    [HarmonyPatch]
    internal static class PlanetGaugeLevelEventEncodePatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.CustomEvents;
        }

        private const string RemovedAutoTileRecoveryKey = "autoTileRecovery";
        private const string RemovedClearOtherConditionsKey = "clearOtherConditions";

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(LevelEvent), nameof(LevelEvent.Encode), new[] { typeof(bool) });
        }

        private static void Prefix(LevelEvent __instance)
        {
            if (!Main.IsEnabled || __instance == null)
            {
                return;
            }

            if (__instance.eventType == PlanetGaugeConditionalLevelEventRegistry.EventType)
            {
                float triggerHealth = __instance.Get<float>(
                    PlanetGaugeConditionalLevelEventRegistry.TriggerHealthKey,
                    PlanetGaugeConditionalLevelEventRegistry.DefaultTriggerHealth);
                __instance[PlanetGaugeConditionalLevelEventRegistry.TriggerHealthKey] =
                    PlanetGaugeConditionalLevelEventRegistry.SanitizeTriggerHealth(triggerHealth);
                return;
            }

            if (__instance.eventType != PlanetGaugeLevelEventRegistry.EventType)
            {
                return;
            }

            PlanetGaugeFloatRule[] rules = PlanetGaugeFloatRules.All;
            for (int index = 0; index < rules.Length; index++)
            {
                __instance[rules[index].Key] = rules[index].Read(__instance);
            }
        }

        private static void Postfix(LevelEvent __instance, Dictionary<string, object> __result)
        {
            if (!Main.IsEnabled || __instance == null || __result == null)
            {
                return;
            }

            PlanetGaugeEventDescriptor descriptor = PlanetGaugeEventCatalog.FindByType(__instance.eventType);
            if (descriptor == null)
            {
                return;
            }

            // 미정의 enum은 ToString()이 숫자를 반환하므로 이벤트 이름으로 저장
            __result["eventType"] = descriptor.EventName;
            if (__instance.eventType == PlanetGaugeLevelEventRegistry.EventType)
            {
                // 0.3.5 이하 레벨의 제거된 속성은 다시 저장하지 않음
                __result.Remove(RemovedAutoTileRecoveryKey);
            }
            else if (__instance.eventType == PlanetGaugeConditionalLevelEventRegistry.EventType)
            {
                __result.Remove(RemovedClearOtherConditionsKey);
            }
        }
    }

    /// Float 입력 보정 / NaN·Infinity는 기본값, 회복 상한은 최소 0.1
    [HarmonyPatch(typeof(ADOFAI.PropertyInfo), nameof(ADOFAI.PropertyInfo.Validate), typeof(float))]
    internal static class PlanetGaugeFloatValidationPatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.CustomEvents;
        }

        private static void Prefix(float value, out float __state)
        {
            __state = value;
        }

        private static void Postfix(
            ADOFAI.PropertyInfo __instance,
            float __state,
            ref float __result)
        {
            if (!Main.IsEnabled || __instance == null)
            {
                return;
            }

            if (ReferenceEquals(__instance.levelEventInfo, PlanetGaugeConditionalLevelEventRegistry.EventInfo))
            {
                if (string.Equals(
                    __instance.name,
                    PlanetGaugeConditionalLevelEventRegistry.TriggerHealthKey,
                    StringComparison.Ordinal))
                {
                    __result = PlanetGaugeConditionalLevelEventRegistry.SanitizeTriggerHealth(__state);
                }

                return;
            }

            if (!ReferenceEquals(__instance.levelEventInfo, PlanetGaugeLevelEventRegistry.EventInfo))
            {
                return;
            }

            PlanetGaugeFloatRule rule = PlanetGaugeFloatRules.Find(__instance.name);
            if (rule != null)
            {
                __result = rule.Sanitize(__state);
            }
        }
    }
}
