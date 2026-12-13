using System.Collections.Generic;
using ADOFAI;
using UnityEngine;

namespace PlanetGauge
{
    internal enum PlanetGaugeConditionalDirection
    {
        BelowOrEqual = 0,
        AboveOrEqual = 1
    }

    /// <summary>
    /// PlanetGauge 체력이 기준값을 지나갈 때 지정된 이벤트 태그를 발동시키는 조건부 이벤트 계약이다.
    /// 레벨 에디터의 이벤트 조절(FxModifiers) 탭에 등록된다.
    /// </summary>
    internal static class PlanetGaugeConditionalLevelEventRegistry
    {
        internal const int NumericEventId = 0x5049;
        internal const string EventName = "SetPlanetGaugeConditionalEvents";

        internal const string ConditionKey = "condition";
        internal const string TriggerHealthKey = "triggerHealth";
        internal const string TriggerTagKey = "triggerTag";
        internal const float DefaultTriggerHealth = 50f;

        internal static readonly LevelEventType EventType = (LevelEventType)NumericEventId;

        private static LevelEventInfo eventInfo;
        private static Sprite registeredIcon;

        internal static LevelEventInfo EventInfo
        {
            get { return eventInfo ?? (eventInfo = CreateEventInfo()); }
        }

        internal static bool IsRegistered
        {
            get { return PlanetGaugeEventRegistration.IsRegistered(NumericEventId, EventName, eventInfo); }
        }

        internal static float SanitizeTriggerHealth(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return DefaultTriggerHealth;
            }

            return value < 0f ? 0f : value;
        }

        internal static void RefreshLocalization()
        {
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, ConditionKey, LocalizedStrings.ConditionalDirectionLabel);
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, TriggerHealthKey, LocalizedStrings.TriggerHealthLabel);
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, TriggerTagKey, LocalizedStrings.TriggerTagLabel);
        }

        internal static bool TryRegister()
        {
            if (!PlanetGaugeEventRegistration.TryRegister(NumericEventId, EventName, EventInfo))
            {
                return false;
            }

            EnsureIcon();
            return true;
        }

        internal static void RollbackRegistration()
        {
            PlanetGaugeEventRegistration.Unregister(NumericEventId, EventName, eventInfo, registeredIcon);
            registeredIcon = null;
        }

        internal static void EnsureIcon()
        {
            PlanetGaugeLevelEventRegistry.EnsureIcon();
            Sprite icon = PlanetGaugeEventRegistration.BorrowIcon(
                EventType,
                PlanetGaugeLevelEventRegistry.EventType,
                LevelEventType.SetConditionalEvents,
                LevelEventType.RepeatEvents);
            if (icon != null)
            {
                registeredIcon = icon;
            }
        }

        private static LevelEventInfo CreateEventInfo()
        {
            LevelEventInfo info = new LevelEventInfo
            {
                name = EventName,
                type = EventType,
                pro = false,
                taroDLC = false,
                executionTime = LevelEventExecutionTime.OnBar,
                allowFirstFloor = true,
                isDecoration = false,
                useGroups = false,
                stretchViewport = false,
                categories = new List<LevelEventCategory> { LevelEventCategory.FxModifiers },
                propertiesInfo = new Dictionary<string, ADOFAI.PropertyInfo>()
            };

            PlanetGaugeEventRegistration.AddProperty(info, PlanetGaugeEventRegistration.CreateEnumProperty(
                info,
                ConditionKey,
                PlanetGaugeConditionalDirection.BelowOrEqual,
                LocalizedStrings.ConditionalDirectionLabel), 0);

            ADOFAI.PropertyInfo triggerHealth = PlanetGaugeEventRegistration.CreateProperty(
                info, TriggerHealthKey, "Float", DefaultTriggerHealth, LocalizedStrings.TriggerHealthLabel);
            triggerHealth.unit = "%";
            triggerHealth.float_min = 0f;
            triggerHealth.float_max = float.MaxValue;
            PlanetGaugeEventRegistration.AddProperty(info, triggerHealth, 1);

            PlanetGaugeEventRegistration.AddProperty(info, PlanetGaugeEventRegistration.CreateProperty(
                info, TriggerTagKey, "String", string.Empty, LocalizedStrings.TriggerTagLabel), 2);
            return info;
        }
    }
}
