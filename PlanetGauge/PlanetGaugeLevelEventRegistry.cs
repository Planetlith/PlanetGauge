using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ADOFAI;
using ADOFAI.LevelEditor.Controls;
using HarmonyLib;
using UnityEngine;

namespace PlanetGauge
{
    internal static class PlanetGaugeLevelEventRegistry
    {
        internal const int NumericEventId = 0x5047;
        internal const string EventName = "SetPlanetGauge";

        internal const string AttributeModeKey = "attributeMode";
        internal const string AttributeEnabledKey = "attributeEnabled";
        internal const string DisableOtherAttributesKey = "disableOtherAttributes";
        internal const string MultiplierPercentKey = "multiplierPercent";
        internal const string RecoveryAmountPercentKey = "recoveryAmountPercent";
        internal const string AllowOverhealingKey = "allowOverhealing";
        internal const string WarningOffsetAngleKey = "warningOffsetAngle";
        internal const string WarningPulseBeatsKey = "warningPulseBeats";
        internal const string FailureProtectionKey = "failureProtection";
        internal const string RecoveryCapEnabledKey = "recoveryCapEnabled";
        internal const string RecoveryCapPercentKey = "recoveryCapPercent";
        internal const string ForceRecoveryCapKey = "forceRecoveryCap";
        internal const string HideGaugeBarKey = "hideGaugeBar";
        internal const string HideGaugeValueKey = "hideGaugeValue";
        internal const string HideAttributeTextKey = "hideAttributeText";
        internal const string HideRateTokenKey = "hideRateToken";
        internal const string HideForceRecoveryVisualsKey = "hideForceRecoveryVisuals";
        internal const string DisableHudHideAnimationKey = "disableHudHideAnimation";
        internal const string DeltaXPerfectKey = "deltaXPerfect";
        internal const string DeltaPerfectKey = "deltaPerfect";
        internal const string DeltaEarlyLatePerfectKey = "deltaEarlyLatePerfect";
        internal const string DeltaVeryEarlyLateKey = "deltaVeryEarlyLate";
        internal const string DeltaTooEarlyKey = "deltaTooEarly";
        internal const string DeltaFailOverloadKey = "deltaFailOverload";
        internal const string DeltaFailMissKey = "deltaFailMiss";
        internal const string DeltaAdjustNoteKey = "deltaAdjustNote";
        internal const string DeltaAdjustLocalizationKey = "planetGauge.deltaAdjustNote";
        internal const string RecoveryAmountNoteKey = "recoveryAmountNote";
        internal const string RecoveryAmountLocalizationKey = "planetGauge.recoveryAmountNote";

        private const string IconRelativePath = "Assets/Gaugeline.png";
        private const float IconPixelsPerUnit = 128f;

        internal static readonly LevelEventType EventType = (LevelEventType)NumericEventId;

        private static LevelEventInfo eventInfo;
        private static Sprite registeredIcon;
        private static Sprite customIcon;
        private static Texture2D customIconTexture;
        private static bool customIconLoadAttempted;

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
            if (eventInfo == null || eventInfo.propertiesInfo == null)
            {
                return;
            }

            SetPropertyLabel(AttributeModeKey, LocalizedStrings.AttributeModeLabel);
            SetPropertyLabel(AttributeEnabledKey, LocalizedStrings.AttributeEnabledLabel);
            SetPropertyLabel(DisableOtherAttributesKey, LocalizedStrings.DisableOtherAttributesLabel);
            SetPropertyLabel(HideGaugeBarKey, LocalizedStrings.HideGaugeBarLabel);
            SetPropertyLabel(HideGaugeValueKey, LocalizedStrings.HideGaugeValueLabel);
            SetPropertyLabel(HideAttributeTextKey, LocalizedStrings.HideAttributeTextLabel);
            SetPropertyLabel(HideRateTokenKey, LocalizedStrings.HideRateTokenLabel);
            SetPropertyLabel(HideForceRecoveryVisualsKey, LocalizedStrings.HideForceRecoveryVisualsLabel);
            SetPropertyLabel(DisableHudHideAnimationKey, LocalizedStrings.DisableHudHideAnimationLabel);
            SetPropertyLabel(MultiplierPercentKey, LocalizedStrings.MultiplierPercentLabel);
            SetPropertyLabel(RecoveryAmountPercentKey, LocalizedStrings.RecoveryAmountLabel);
            SetPropertyLabel(AllowOverhealingKey, LocalizedStrings.AllowOverhealingLabel);
            SetPropertyLabel(WarningOffsetAngleKey, LocalizedStrings.WarningOffsetLabel);
            SetPropertyLabel(WarningPulseBeatsKey, LocalizedStrings.WarningPulseLabel);
            SetPropertyLabel(FailureProtectionKey, LocalizedStrings.FailureProtectionLabel);
            SetPropertyLabel(RecoveryCapEnabledKey, LocalizedStrings.RecoveryCapEnabledLabel);
            SetPropertyLabel(RecoveryCapPercentKey, LocalizedStrings.RecoveryCapLabel);
            SetPropertyLabel(ForceRecoveryCapKey, LocalizedStrings.ForceRecoveryCapLabel);
            SetPropertyLabel(DeltaXPerfectKey, LocalizedStrings.DeltaXPerfectLabel);
            SetPropertyLabel(DeltaPerfectKey, LocalizedStrings.DeltaPerfectLabel);
            SetPropertyLabel(DeltaEarlyLatePerfectKey, LocalizedStrings.DeltaEarlyLatePerfectLabel);
            SetPropertyLabel(DeltaVeryEarlyLateKey, LocalizedStrings.DeltaVeryEarlyLateLabel);
            SetPropertyLabel(DeltaTooEarlyKey, LocalizedStrings.DeltaTooEarlyLabel);
            SetPropertyLabel(DeltaFailOverloadKey, LocalizedStrings.DeltaFailOverloadLabel);
            SetPropertyLabel(DeltaFailMissKey, LocalizedStrings.DeltaFailMissLabel);
        }

        private static void SetPropertyLabel(string propertyName, string label)
        {
            PlanetGaugeEventRegistration.SetPropertyLabel(eventInfo, propertyName, label);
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
            DestroyCustomIcon();
            customIconLoadAttempted = false;
        }

        internal static void EnsureIcon()
        {
            if (GCS.levelEventIcons == null || GCS.levelEventIcons.ContainsKey(EventType))
            {
                return;
            }

            Sprite icon = GetCustomIcon();
            if (icon != null)
            {
                registeredIcon = icon;
                GCS.levelEventIcons[EventType] = icon;
                return;
            }

            // 외부 아이콘이 없거나 손상된 경우에만 게임의 설정 이벤트 아이콘을 빌린다.
            icon = PlanetGaugeEventRegistration.BorrowIcon(
                EventType,
                LevelEventType.EventSettings,
                LevelEventType.SetSpeed);
            if (icon != null)
            {
                registeredIcon = icon;
            }
        }

        private static Sprite GetCustomIcon()
        {
            if (customIcon != null)
            {
                return customIcon;
            }

            if (customIconLoadAttempted)
            {
                return null;
            }

            customIconLoadAttempted = true;
            string iconPath = string.IsNullOrEmpty(Main.ModDirectory)
                ? null
                : Path.Combine(Main.ModDirectory, IconRelativePath);
            if (string.IsNullOrEmpty(iconPath) || !File.Exists(iconPath))
            {
                if (Main.Logger != null)
                {
                    Main.Logger.Warning(
                        "PlanetGauge 이벤트 아이콘을 찾지 못해 기본 아이콘을 사용합니다: "
                        + (iconPath ?? IconRelativePath));
                }

                return null;
            }

            Texture2D texture = null;
            try
            {
                byte[] pngBytes = File.ReadAllBytes(iconPath);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                texture.name = "PlanetGauge.EventIcon.Texture";
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;
                if (!GaugeSkinManager.LoadPng(texture, pngBytes))
                {
                    throw new InvalidDataException("PNG 데이터를 Unity Texture2D로 변환하지 못했습니다.");
                }

                /*
                 * 원본이 현재 300x300이어도 에디터의 고정 아이콘 슬롯이 크기를 맞춘다.
                 * 128 PPU를 사용해 추후 128x128 파일로 교체해도 동일한 스케일 계약을 유지한다.
                 */
                customIcon = Sprite.Create(
                    texture,
                    new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f),
                    IconPixelsPerUnit);
                if (customIcon == null)
                {
                    throw new InvalidOperationException("Texture2D에서 Sprite를 생성하지 못했습니다.");
                }

                customIcon.name = "PlanetGauge.EventIcon";
                customIconTexture = texture;
                return customIcon;
            }
            catch (Exception exception)
            {
                if (customIcon != null)
                {
                    UnityEngine.Object.Destroy(customIcon);
                }

                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }

                customIcon = null;
                customIconTexture = null;
                Main.LogException(
                    "PlanetGauge 이벤트 아이콘 로드에 실패해 기본 아이콘을 사용합니다: " + iconPath,
                    exception);
                return null;
            }
        }

        private static void DestroyCustomIcon()
        {
            if (customIcon != null)
            {
                UnityEngine.Object.Destroy(customIcon);
                customIcon = null;
            }

            if (customIconTexture != null)
            {
                UnityEngine.Object.Destroy(customIconTexture);
                customIconTexture = null;
            }
        }

        internal static MethodInfo FindParseEnumMethod()
        {
            MethodInfo[] methods = typeof(RDUtils).GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            for (int index = 0; index < methods.Length; index++)
            {
                MethodInfo method = methods[index];
                Type[] genericArguments = method.GetGenericArguments();
                ParameterInfo[] parameters = method.GetParameters();
                if (method.Name == "ParseEnum"
                    && method.IsGenericMethodDefinition
                    && genericArguments.Length == 1
                    && parameters.Length == 2
                    && parameters[0].ParameterType == typeof(string)
                    && parameters[1].ParameterType == genericArguments[0]
                    && method.ReturnType == genericArguments[0])
                {
                    return method.MakeGenericMethod(typeof(LevelEventType));
                }
            }

            return null;
        }

        internal static ConstructorInfo FindLevelEventConstructor()
        {
            return AccessTools.Constructor(
                typeof(LevelEvent),
                new[]
                {
                    typeof(int),
                    typeof(LevelEventType),
                    typeof(LevelEventInfo),
                    typeof(Dictionary<string, object>),
                    typeof(Dictionary<string, bool>),
                    typeof(bool),
                    typeof(bool),
                    typeof(bool)
                });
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
                categories = new List<LevelEventCategory> { LevelEventCategory.Gameplay },
                propertiesInfo = new Dictionary<string, ADOFAI.PropertyInfo>()
            };

            ADOFAI.PropertyInfo attributeMode = CreateProperty(
                info,
                AttributeModeKey,
                "Enum:" + typeof(PlanetGaugeAttributeMode).AssemblyQualifiedName,
                PlanetGaugeAttributeMode.Normal.ToString(),
                LocalizedStrings.AttributeModeLabel);
            MakeOptional(attributeMode, true);
            AddProperty(info, attributeMode, 0);

            ADOFAI.PropertyInfo attributeEnabled = CreateProperty(
                info,
                AttributeEnabledKey,
                "Bool",
                true,
                LocalizedStrings.AttributeEnabledLabel);
            AddAttributeShowConditions(attributeEnabled);
            AddProperty(info, attributeEnabled, 1);

            ADOFAI.PropertyInfo disableOthers = CreateProperty(
                info,
                DisableOtherAttributesKey,
                "Bool",
                false,
                LocalizedStrings.DisableOtherAttributesLabel);
            AddAttributeShowConditions(disableOthers);
            disableOthers.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.Normal.ToString()));
            disableOthers.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.ForceRecovery.ToString()));
            AddProperty(info, disableOthers, 2);

            ADOFAI.PropertyInfo hideGaugeBar = CreateProperty(
                info,
                HideGaugeBarKey,
                "Bool",
                true,
                LocalizedStrings.HideGaugeBarLabel);
            AddHudHideShowCondition(hideGaugeBar);
            AddProperty(info, hideGaugeBar, 3);

            ADOFAI.PropertyInfo hideGaugeValue = CreateProperty(
                info,
                HideGaugeValueKey,
                "Bool",
                true,
                LocalizedStrings.HideGaugeValueLabel);
            AddHudHideShowCondition(hideGaugeValue);
            AddProperty(info, hideGaugeValue, 4);

            ADOFAI.PropertyInfo hideAttributeText = CreateProperty(
                info,
                HideAttributeTextKey,
                "Bool",
                true,
                LocalizedStrings.HideAttributeTextLabel);
            AddHudHideShowCondition(hideAttributeText);
            AddProperty(info, hideAttributeText, 5);

            ADOFAI.PropertyInfo hideRateToken = CreateProperty(
                info,
                HideRateTokenKey,
                "Bool",
                true,
                LocalizedStrings.HideRateTokenLabel);
            AddHudHideShowCondition(hideRateToken);
            AddProperty(info, hideRateToken, 6);

            ADOFAI.PropertyInfo hideForceRecoveryVisuals = CreateProperty(
                info,
                HideForceRecoveryVisualsKey,
                "Bool",
                true,
                LocalizedStrings.HideForceRecoveryVisualsLabel);
            AddHudHideShowCondition(hideForceRecoveryVisuals);
            AddProperty(info, hideForceRecoveryVisuals, 7);

            ADOFAI.PropertyInfo disableHudHideAnimation = CreateProperty(
                info,
                DisableHudHideAnimationKey,
                "Bool",
                false,
                LocalizedStrings.DisableHudHideAnimationLabel);
            AddHudHideShowCondition(disableHudHideAnimation);
            AddProperty(info, disableHudHideAnimation, 8);

            ADOFAI.PropertyInfo multiplier = CreateFloatProperty(
                info, PlanetGaugeFloatRules.Multiplier, LocalizedStrings.MultiplierPercentLabel, "%", 0f, float.MaxValue);
            multiplier.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AmplifyDecrease.ToString()));
            multiplier.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AmplifyIncrease.ToString()));
            multiplier.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AmplifyBoth.ToString()));
            MakeOptional(multiplier, false);
            AddProperty(info, multiplier, 9);

            ADOFAI.PropertyInfo recoveryAmount = CreateFloatProperty(
                info, PlanetGaugeFloatRules.RecoveryAmount, LocalizedStrings.RecoveryAmountLabel, "%", float.MinValue, float.MaxValue);
            recoveryAmount.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.ForceRecovery.ToString()));
            AddProperty(info, recoveryAmount, 10);

            ADOFAI.PropertyInfo allowOverhealing = CreateProperty(
                info,
                AllowOverhealingKey,
                "Bool",
                false,
                LocalizedStrings.AllowOverhealingLabel);
            allowOverhealing.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.ForceRecovery.ToString()));
            AddProperty(info, allowOverhealing, 11);

            ADOFAI.PropertyInfo warningOffset = CreateProperty(
                info,
                WarningOffsetAngleKey,
                "Float",
                PlanetGaugeFloatRules.WarningOffsetAngle.Default,
                LocalizedStrings.WarningOffsetLabel);
            warningOffset.unit = "°";
            warningOffset.float_max = 0f;
            warningOffset.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.ForceRecovery.ToString()));
            AddProperty(info, warningOffset, 12);

            ADOFAI.PropertyInfo warningPulse = CreateFloatProperty(
                info, PlanetGaugeFloatRules.WarningPulseBeats, LocalizedStrings.WarningPulseLabel, "beats", 0.0125f, float.MaxValue);
            warningPulse.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.ForceRecovery.ToString()));
            AddProperty(info, warningPulse, 13);

            ADOFAI.PropertyInfo recoveryAmountNote = CreateNoteProperty(
                info,
                RecoveryAmountNoteKey,
                RecoveryAmountLocalizationKey);
            recoveryAmountNote.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.ForceRecovery.ToString()));
            AddProperty(info, recoveryAmountNote, 14);

            ADOFAI.PropertyInfo failureProtection = CreateProperty(
                info,
                FailureProtectionKey,
                "Bool",
                true,
                LocalizedStrings.FailureProtectionLabel);
            MakeOptional(failureProtection, false);
            AddProperty(info, failureProtection, 15);

            ADOFAI.PropertyInfo recoveryCapEnabled = CreateProperty(
                info,
                RecoveryCapEnabledKey,
                "Bool",
                false,
                LocalizedStrings.RecoveryCapEnabledLabel);
            MakeOptional(recoveryCapEnabled, false);
            AddProperty(info, recoveryCapEnabled, 16);

            ADOFAI.PropertyInfo recoveryCap = CreateFloatProperty(
                info, PlanetGaugeFloatRules.RecoveryCap, LocalizedStrings.RecoveryCapLabel, "%", 0.1f, float.MaxValue);
            // PropertyInfo.ValueMatch는 Bool 조건에서 소문자 "true"를 요구한다.
            recoveryCap.showIfVals.Add(Tuple.Create(RecoveryCapEnabledKey, "true"));
            AddProperty(info, recoveryCap, 17);

            ADOFAI.PropertyInfo forceCap = CreateProperty(
                info,
                ForceRecoveryCapKey,
                "Bool",
                true,
                LocalizedStrings.ForceRecoveryCapLabel);
            forceCap.showIfVals.Add(Tuple.Create(RecoveryCapEnabledKey, "true"));
            AddProperty(info, forceCap, 18);

            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaXPerfect, LocalizedStrings.DeltaXPerfectLabel, 19);
            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaPerfect, LocalizedStrings.DeltaPerfectLabel, 20);
            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaEarlyLatePerfect, LocalizedStrings.DeltaEarlyLatePerfectLabel, 21);
            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaVeryEarlyLate, LocalizedStrings.DeltaVeryEarlyLateLabel, 22);
            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaTooEarly, LocalizedStrings.DeltaTooEarlyLabel, 23);
            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaFailOverload, LocalizedStrings.DeltaFailOverloadLabel, 24);
            AddDeltaProperty(info, PlanetGaugeFloatRules.DeltaFailMiss, LocalizedStrings.DeltaFailMissLabel, 25);

            ADOFAI.PropertyInfo deltaAdjustNote = CreateNoteProperty(
                info,
                DeltaAdjustNoteKey,
                DeltaAdjustLocalizationKey);
            deltaAdjustNote.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.AdjustJudgementDelta.ToString()));
            AddProperty(info, deltaAdjustNote, 26);

            return info;
        }

        private static void AddDeltaProperty(
            LevelEventInfo info,
            PlanetGaugeFloatRule rule,
            string label,
            int order)
        {
            ADOFAI.PropertyInfo property = CreateFloatProperty(info, rule, label, "%", float.MinValue, float.MaxValue);
            property.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.AdjustJudgementDelta.ToString()));
            AddProperty(info, property, order);
        }

        private static void AddAttributeShowConditions(ADOFAI.PropertyInfo property)
        {
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.BlockRecovery.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AmplifyDecrease.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AmplifyIncrease.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AmplifyBoth.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.Blindfold.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.HideGaugeHud.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.XPlanetGauge.ToString()));
            property.showIfVals.Add(Tuple.Create(AttributeModeKey, PlanetGaugeAttributeMode.AdjustJudgementDelta.ToString()));
        }

        private static void AddHudHideShowCondition(ADOFAI.PropertyInfo property)
        {
            property.showIfVals.Add(Tuple.Create(
                AttributeModeKey,
                PlanetGaugeAttributeMode.HideGaugeHud.ToString()));
        }

        private static ADOFAI.PropertyInfo CreateProperty(
            LevelEventInfo info,
            string name,
            string type,
            object defaultValue,
            string label)
        {
            return PlanetGaugeEventRegistration.CreateProperty(info, name, type, defaultValue, label);
        }

        /// <summary>Float 속성의 기본값은 <see cref="PlanetGaugeFloatRules"/>에서 가져온다.</summary>
        private static ADOFAI.PropertyInfo CreateFloatProperty(
            LevelEventInfo info,
            PlanetGaugeFloatRule rule,
            string label,
            string unit,
            float minimum,
            float maximum)
        {
            ADOFAI.PropertyInfo property = CreateProperty(info, rule.Key, "Float", rule.Default, label);
            property.unit = unit;
            property.float_min = minimum;
            property.float_max = maximum;
            return property;
        }

        private static ADOFAI.PropertyInfo CreateNoteProperty(
            LevelEventInfo info,
            string name,
            string noteKey)
        {
            Dictionary<string, object> schema = new Dictionary<string, object>
            {
                { "name", name },
                { "type", "Note" },
                { "noteKey", noteKey },
                { "encode", false }
            };

            return new ADOFAI.PropertyInfo(schema, info);
        }

        private static void MakeOptional(ADOFAI.PropertyInfo property, bool startEnabled)
        {
            property.canBeDisabled = true;
            property.startEnabled = startEnabled;
        }

        private static void AddProperty(LevelEventInfo info, ADOFAI.PropertyInfo property, int order)
        {
            PlanetGaugeEventRegistration.AddProperty(info, property, order);
        }
    }

}
