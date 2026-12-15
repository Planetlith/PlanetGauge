using System.Collections.Generic;
using ADOFAI;
using UnityEngine;

namespace PlanetGauge
{
    internal enum PlanetGaugeSkinGaugeType
    {
        Horizontal = 0,
        Vertical = 1
    }

    /// 태그 장식용 스킨 이벤트 / 판정·기본 HUD와 무관
    internal static class PlanetGaugeSkinLevelEventRegistry
    {
        internal const int NumericEventId = 0x5048;
        internal const string EventName = "PlanetgaugeSkin";

        internal const string TargetTagKey = "targetTag";
        internal const string EnabledKey = "enabled";
        internal const string GaugeTypeKey = "gaugeType";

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

        internal static void RefreshLocalization()
        {
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, TargetTagKey, LocalizedStrings.TargetTagLabel);
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, EnabledKey, LocalizedStrings.SkinEnabledLabel);
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, GaugeTypeKey, LocalizedStrings.GaugeTypeLabel);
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
                LevelEventType.MoveDecorations,
                LevelEventType.AddDecoration);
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
                // 장식을 대상으로 하는 타일 이벤트 / AddDecoration 아님
                isDecoration = false,
                useGroups = false,
                stretchViewport = false,
                categories = new List<LevelEventCategory> { LevelEventCategory.DecorationFx },
                propertiesInfo = new Dictionary<string, ADOFAI.PropertyInfo>()
            };

            PlanetGaugeEventRegistration.AddProperty(info, PlanetGaugeEventRegistration.CreateProperty(
                info, TargetTagKey, "String", string.Empty, LocalizedStrings.TargetTagLabel), 0);
            PlanetGaugeEventRegistration.AddProperty(info, PlanetGaugeEventRegistration.CreateProperty(
                info, EnabledKey, "Bool", true, LocalizedStrings.SkinEnabledLabel), 1);
            PlanetGaugeEventRegistration.AddProperty(info, PlanetGaugeEventRegistration.CreateEnumProperty(
                info, GaugeTypeKey, PlanetGaugeSkinGaugeType.Horizontal, LocalizedStrings.GaugeTypeLabel), 2);
            return info;
        }
    }
}
