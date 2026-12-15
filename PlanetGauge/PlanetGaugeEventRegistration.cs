using System;
using System.Collections.Generic;
using ADOFAI;
using HarmonyLib;
using UnityEngine;

namespace PlanetGauge
{
    internal sealed class PlanetGaugeEventDescriptor
    {
        internal PlanetGaugeEventDescriptor(
            int numericId,
            string eventName,
            Func<LevelEventInfo> getInfo,
            Func<bool> isRegistered,
            Func<bool> tryRegister,
            Action rollback,
            Action ensureIcon,
            Func<string> getDisplayName,
            Func<bool> isAvailable)
        {
            IsAvailable = isAvailable;
            NumericId = numericId;
            EventName = eventName;
            EventType = (LevelEventType)numericId;
            NumericKey = numericId.ToString();
            GetInfo = getInfo;
            IsRegistered = isRegistered;
            TryRegister = tryRegister;
            Rollback = rollback;
            EnsureIcon = ensureIcon;
            GetDisplayName = getDisplayName;
        }

        internal int NumericId { get; }
        internal string EventName { get; }
        internal LevelEventType EventType { get; }
        internal string NumericKey { get; }
        internal Func<LevelEventInfo> GetInfo { get; }
        internal Func<bool> IsRegistered { get; }
        internal Func<bool> TryRegister { get; }
        internal Action Rollback { get; }
        internal Action EnsureIcon { get; }
        internal Func<string> GetDisplayName { get; }

        internal Func<bool> IsAvailable { get; }
    }

    internal static class PlanetGaugeEventCatalog
    {
        /// 등록 순서 = 인스펙터 대체 선택 우선순위
        internal static readonly PlanetGaugeEventDescriptor[] All =
        {
            new PlanetGaugeEventDescriptor(
                PlanetGaugeLevelEventRegistry.NumericEventId,
                PlanetGaugeLevelEventRegistry.EventName,
                () => PlanetGaugeLevelEventRegistry.EventInfo,
                () => PlanetGaugeLevelEventRegistry.IsRegistered,
                PlanetGaugeLevelEventRegistry.TryRegister,
                PlanetGaugeLevelEventRegistry.RollbackRegistration,
                PlanetGaugeLevelEventRegistry.EnsureIcon,
                () => LocalizedStrings.GaugeEventName,
                () => PlanetGaugeFeatures.CustomEvents),
            new PlanetGaugeEventDescriptor(
                PlanetGaugeSkinLevelEventRegistry.NumericEventId,
                PlanetGaugeSkinLevelEventRegistry.EventName,
                () => PlanetGaugeSkinLevelEventRegistry.EventInfo,
                () => PlanetGaugeSkinLevelEventRegistry.IsRegistered,
                PlanetGaugeSkinLevelEventRegistry.TryRegister,
                PlanetGaugeSkinLevelEventRegistry.RollbackRegistration,
                PlanetGaugeSkinLevelEventRegistry.EnsureIcon,
                () => LocalizedStrings.SkinEventName,
                () => PlanetGaugeFeatures.DecorationSkin),
            new PlanetGaugeEventDescriptor(
                PlanetGaugeConditionalLevelEventRegistry.NumericEventId,
                PlanetGaugeConditionalLevelEventRegistry.EventName,
                () => PlanetGaugeConditionalLevelEventRegistry.EventInfo,
                () => PlanetGaugeConditionalLevelEventRegistry.IsRegistered,
                PlanetGaugeConditionalLevelEventRegistry.TryRegister,
                PlanetGaugeConditionalLevelEventRegistry.RollbackRegistration,
                PlanetGaugeConditionalLevelEventRegistry.EnsureIcon,
                () => LocalizedStrings.ConditionalEventName,
                () => PlanetGaugeFeatures.ConditionalEvents)
        };

        internal static PlanetGaugeEventDescriptor FindByName(string eventName)
        {
            if (string.IsNullOrEmpty(eventName))
            {
                return null;
            }

            for (int index = 0; index < All.Length; index++)
            {
                if (string.Equals(eventName, All[index].EventName, StringComparison.OrdinalIgnoreCase))
                {
                    return All[index];
                }
            }

            return null;
        }

        internal static PlanetGaugeEventDescriptor FindByType(LevelEventType eventType)
        {
            for (int index = 0; index < All.Length; index++)
            {
                if (All[index].EventType == eventType)
                {
                    return All[index];
                }
            }

            return null;
        }

        internal static bool AllRegistered()
        {
            for (int index = 0; index < All.Length; index++)
            {
                if (All[index].IsAvailable() && !All[index].IsRegistered())
                {
                    return false;
                }
            }

            return true;
        }

        /// 게임 사전이 준비되지 않았으면 false / API가 없는 이벤트는 건너뛰기
        internal static bool TryRegisterAll()
        {
            bool allRegistered = true;
            for (int index = 0; index < All.Length; index++)
            {
                if (All[index].IsAvailable())
                {
                    allRegistered &= All[index].TryRegister();
                }
            }

            return allRegistered;
        }

        internal static void RollbackExcept(bool[] wasRegistered)
        {
            for (int index = 0; index < All.Length; index++)
            {
                if (!wasRegistered[index])
                {
                    All[index].Rollback();
                }
            }
        }

        internal static bool[] SnapshotRegistered()
        {
            bool[] result = new bool[All.Length];
            for (int index = 0; index < All.Length; index++)
            {
                result[index] = All[index].IsRegistered();
            }

            return result;
        }

        internal static void EnsureIcons()
        {
            for (int index = 0; index < All.Length; index++)
            {
                if (All[index].IsAvailable())
                {
                    All[index].EnsureIcon();
                }
            }
        }
    }

    internal static class PlanetGaugeEventRegistration
    {
        internal static bool AreGameRegistriesReady()
        {
            if (GCS.levelEventsInfo == null || GCS.levelEventTypeString == null)
            {
                return false;
            }

            LevelEventInfo nativeInfo;
            string nativeName;
            return GCS.levelEventsInfo.TryGetValue(nameof(LevelEventType.SetSpeed), out nativeInfo)
                && nativeInfo != null
                && GCS.levelEventTypeString.TryGetValue(LevelEventType.SetSpeed, out nativeName)
                && string.Equals(nativeName, nameof(LevelEventType.SetSpeed), StringComparison.Ordinal);
        }

        internal static bool IsRegistered(int numericId, string eventName, LevelEventInfo info)
        {
            if (info == null || GCS.levelEventsInfo == null || GCS.levelEventTypeString == null)
            {
                return false;
            }

            LevelEventInfo registeredInfo;
            string registeredName;
            return GCS.levelEventsInfo.TryGetValue(numericId.ToString(), out registeredInfo)
                && ReferenceEquals(registeredInfo, info)
                && GCS.levelEventTypeString.TryGetValue((LevelEventType)numericId, out registeredName)
                && string.Equals(registeredName, eventName, StringComparison.Ordinal);
        }

        /// 숫자 키로만 등록 / 이름 키도 넣으면 에디터 버튼 중복
        internal static bool TryRegister(int numericId, string eventName, LevelEventInfo info)
        {
            if (!AreGameRegistriesReady())
            {
                return false;
            }

            LevelEventType eventType = (LevelEventType)numericId;
            LevelEventInfo existingInfo;
            if (GCS.levelEventsInfo.TryGetValue(numericId.ToString(), out existingInfo)
                && !ReferenceEquals(existingInfo, info))
            {
                throw new InvalidOperationException(
                    "커스텀 이벤트 ID " + numericId + "가 다른 이벤트에서 이미 사용 중입니다.");
            }

            string existingName;
            if (GCS.levelEventTypeString.TryGetValue(eventType, out existingName)
                && !string.Equals(existingName, eventName, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "커스텀 이벤트 ID " + numericId + "가 " + existingName + " 이벤트와 충돌합니다.");
            }

            GCS.levelEventsInfo[numericId.ToString()] = info;
            GCS.levelEventTypeString[eventType] = eventName;
            return true;
        }

        internal static void Unregister(
            int numericId,
            string eventName,
            LevelEventInfo info,
            Sprite registeredIcon)
        {
            LevelEventType eventType = (LevelEventType)numericId;
            LevelEventInfo registeredInfo;
            if (GCS.levelEventsInfo != null
                && GCS.levelEventsInfo.TryGetValue(numericId.ToString(), out registeredInfo)
                && ReferenceEquals(registeredInfo, info))
            {
                GCS.levelEventsInfo.Remove(numericId.ToString());
            }

            string registeredName;
            if (GCS.levelEventTypeString != null
                && GCS.levelEventTypeString.TryGetValue(eventType, out registeredName)
                && string.Equals(registeredName, eventName, StringComparison.Ordinal))
            {
                GCS.levelEventTypeString.Remove(eventType);
            }

            Sprite currentIcon;
            if (registeredIcon != null
                && GCS.levelEventIcons != null
                && GCS.levelEventIcons.TryGetValue(eventType, out currentIcon)
                && ReferenceEquals(currentIcon, registeredIcon))
            {
                GCS.levelEventIcons.Remove(eventType);
            }
        }

        internal static Sprite BorrowIcon(LevelEventType eventType, params LevelEventType[] candidates)
        {
            if (GCS.levelEventIcons == null || GCS.levelEventIcons.ContainsKey(eventType))
            {
                return null;
            }

            for (int index = 0; index < candidates.Length; index++)
            {
                Sprite icon;
                if (GCS.levelEventIcons.TryGetValue(candidates[index], out icon) && icon != null)
                {
                    GCS.levelEventIcons[eventType] = icon;
                    return icon;
                }
            }

            return null;
        }

        internal static ADOFAI.PropertyInfo CreateProperty(
            LevelEventInfo info,
            string name,
            string type,
            object defaultValue,
            string label)
        {
            Dictionary<string, object> schema = new Dictionary<string, object>
            {
                { "name", name },
                { "type", type },
                { "default", defaultValue },
                { "customLabel", label }
            };

            return new ADOFAI.PropertyInfo(schema, info);
        }

        internal static ADOFAI.PropertyInfo CreateEnumProperty<TEnum>(
            LevelEventInfo info,
            string name,
            TEnum defaultValue,
            string label)
            where TEnum : struct
        {
            return CreateProperty(
                info,
                name,
                "Enum:" + typeof(TEnum).AssemblyQualifiedName,
                defaultValue.ToString(),
                label);
        }

        internal static void AddProperty(LevelEventInfo info, ADOFAI.PropertyInfo property, int order)
        {
            property.order = order;
            info.propertiesInfo.Add(property.name, property);
        }

        internal static void SetPropertyLabel(LevelEventInfo info, string propertyName, string label)
        {
            ADOFAI.PropertyInfo property;
            if (info != null
                && info.propertiesInfo != null
                && info.propertiesInfo.TryGetValue(propertyName, out property)
                && property != null)
            {
                property.customLabel = label;
                if (property.dict != null)
                {
                    property.dict["customLabel"] = label;
                }
            }
        }

        internal static bool IsPropertyEnabled(LevelEvent levelEvent, string propertyName)
        {
            bool disabled;
            return levelEvent.disabled == null
                || !levelEvent.disabled.TryGetValue(propertyName, out disabled)
                || !disabled;
        }

        internal static void RequireMethod(Type type, string name, Type[] parameterTypes)
        {
            if (AccessTools.Method(type, name, parameterTypes) == null)
            {
                throw new MissingMethodException(
                    "호환성에 필요한 게임 메서드를 찾을 수 없습니다: " + type.FullName + "." + name);
            }
        }
    }
}
