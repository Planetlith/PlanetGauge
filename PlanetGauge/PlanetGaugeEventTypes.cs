using System;
using ADOFAI;
using UnityEngine;

namespace PlanetGauge
{
    /// <summary>
    /// 레벨 이벤트의 "속성 설정" 드롭다운에 저장되는 값이다.
    /// 실제 판정값 반영은 <see cref="GaugeRuntime"/>가 담당한다.
    /// </summary>
    internal enum PlanetGaugeAttributeMode
    {
        Normal = 0,
        BlockRecovery = 1,
        AmplifyDecrease = 2,
        AmplifyIncrease = 3,
        AmplifyBoth = 4,
        Blindfold = 5,
        ForceRecovery = 6,
        HideGaugeHud = 7,
        XPlanetGauge = 8,
        AdjustJudgementDelta = 9
    }

    internal readonly struct PlanetGaugeJudgementDeltas
    {
        internal static readonly PlanetGaugeJudgementDeltas Default = new PlanetGaugeJudgementDeltas(
            GaugeRuntime.PerfectDelta,
            GaugeRuntime.XPlanetGaugePerfectDelta,
            GaugeRuntime.EarlyPerfectDelta,
            GaugeRuntime.VeryEarlyDelta,
            GaugeRuntime.TooEarlyDelta,
            GaugeRuntime.FailOverloadDelta,
            GaugeRuntime.FailMissDelta);

        internal PlanetGaugeJudgementDeltas(
            float xPerfect,
            float perfect,
            float earlyLatePerfect,
            float veryEarlyLate,
            float tooEarly,
            float failOverload,
            float failMiss)
        {
            XPerfect = PlanetGaugeValueRules.SanitizeFinite(xPerfect, GaugeRuntime.PerfectDelta);
            Perfect = PlanetGaugeValueRules.SanitizeFinite(perfect, GaugeRuntime.XPlanetGaugePerfectDelta);
            EarlyLatePerfect = PlanetGaugeValueRules.SanitizeFinite(earlyLatePerfect, GaugeRuntime.EarlyPerfectDelta);
            VeryEarlyLate = PlanetGaugeValueRules.SanitizeFinite(veryEarlyLate, GaugeRuntime.VeryEarlyDelta);
            TooEarly = PlanetGaugeValueRules.SanitizeFinite(tooEarly, GaugeRuntime.TooEarlyDelta);
            FailOverload = PlanetGaugeValueRules.SanitizeFinite(failOverload, GaugeRuntime.FailOverloadDelta);
            FailMiss = PlanetGaugeValueRules.SanitizeFinite(failMiss, GaugeRuntime.FailMissDelta);
        }

        internal float XPerfect { get; }
        internal float Perfect { get; }
        internal float EarlyLatePerfect { get; }
        internal float VeryEarlyLate { get; }
        internal float TooEarly { get; }
        internal float FailOverload { get; }
        internal float FailMiss { get; }

        internal static PlanetGaugeJudgementDeltas Read(LevelEvent levelEvent)
        {
            return new PlanetGaugeJudgementDeltas(
                PlanetGaugeFloatRules.DeltaXPerfect.Read(levelEvent),
                PlanetGaugeFloatRules.DeltaPerfect.Read(levelEvent),
                PlanetGaugeFloatRules.DeltaEarlyLatePerfect.Read(levelEvent),
                PlanetGaugeFloatRules.DeltaVeryEarlyLate.Read(levelEvent),
                PlanetGaugeFloatRules.DeltaTooEarly.Read(levelEvent),
                PlanetGaugeFloatRules.DeltaFailOverload.Read(levelEvent),
                PlanetGaugeFloatRules.DeltaFailMiss.Read(levelEvent));
        }

        internal bool EqualsApproximate(PlanetGaugeJudgementDeltas other)
        {
            return Mathf.Approximately(XPerfect, other.XPerfect)
                && Mathf.Approximately(Perfect, other.Perfect)
                && Mathf.Approximately(EarlyLatePerfect, other.EarlyLatePerfect)
                && Mathf.Approximately(VeryEarlyLate, other.VeryEarlyLate)
                && Mathf.Approximately(TooEarly, other.TooEarly)
                && Mathf.Approximately(FailOverload, other.FailOverload)
                && Mathf.Approximately(FailMiss, other.FailMiss);
        }
    }

    internal enum PlanetGaugeRateSource
    {
        None,
        Increase,
        Decrease,
        Both
    }

    internal struct PlanetGaugeRateChannel
    {
        internal PlanetGaugeRateChannel(bool enabled, float percent, PlanetGaugeRateSource source)
        {
            Enabled = enabled;
            Percent = PlanetGaugeValueRules.SanitizeMultiplier(percent);
            Source = enabled ? source : PlanetGaugeRateSource.None;
        }

        internal bool Enabled { get; }
        internal float Percent { get; }
        internal PlanetGaugeRateSource Source { get; }

        internal static PlanetGaugeRateChannel Disabled
        {
            get { return new PlanetGaugeRateChannel(false, 100f, PlanetGaugeRateSource.None); }
        }
    }

    internal struct PlanetGaugeEventSettings
    {
        internal static readonly PlanetGaugeEventSettings Default = new PlanetGaugeEventSettings(
            false,
            PlanetGaugeRateChannel.Disabled,
            PlanetGaugeRateChannel.Disabled,
            100f,
            100f,
            100f,
            false,
            true,
            false,
            100f,
            false,
            false,
            PlanetGaugeJudgementDeltas.Default);

        internal PlanetGaugeEventSettings(
            bool recoveryBlocked,
            PlanetGaugeRateChannel recoveryRate,
            PlanetGaugeRateChannel damageRate,
            float configuredIncreasePercent,
            float configuredDecreasePercent,
            float configuredBothPercent,
            bool blindfoldEnabled,
            bool failureProtection,
            bool recoveryCapEnabled,
            float recoveryCapPercent,
            bool xPlanetGaugeEnabled,
            bool customDeltasEnabled,
            PlanetGaugeJudgementDeltas customDeltas)
        {
            RecoveryBlocked = recoveryBlocked;
            RecoveryRate = recoveryRate;
            DamageRate = damageRate;
            ConfiguredIncreasePercent = PlanetGaugeValueRules.SanitizeMultiplier(configuredIncreasePercent);
            ConfiguredDecreasePercent = PlanetGaugeValueRules.SanitizeMultiplier(configuredDecreasePercent);
            ConfiguredBothPercent = PlanetGaugeValueRules.SanitizeMultiplier(configuredBothPercent);
            BlindfoldEnabled = blindfoldEnabled;
            FailureProtection = failureProtection;
            RecoveryCapEnabled = recoveryCapEnabled;
            RecoveryCapPercent = recoveryCapPercent;
            XPlanetGaugeEnabled = xPlanetGaugeEnabled;
            CustomDeltasEnabled = customDeltasEnabled;
            CustomDeltas = customDeltasEnabled ? customDeltas : PlanetGaugeJudgementDeltas.Default;
        }

        internal bool RecoveryBlocked { get; }
        internal PlanetGaugeRateChannel RecoveryRate { get; }
        internal PlanetGaugeRateChannel DamageRate { get; }
        internal float ConfiguredIncreasePercent { get; }
        internal float ConfiguredDecreasePercent { get; }
        internal float ConfiguredBothPercent { get; }

        internal bool BlindfoldEnabled { get; }

        internal bool FailureProtection { get; }

        internal bool RecoveryCapEnabled { get; }

        internal float RecoveryCapPercent { get; }
        internal bool XPlanetGaugeEnabled { get; }
        internal bool CustomDeltasEnabled { get; }
        internal PlanetGaugeJudgementDeltas CustomDeltas { get; }
    }

    /// <summary>
    /// 이벤트 하나가 현재 런타임 설정 중 어떤 값만 바꿀지 나타낸다.
    /// PropertyInfo의 O/X 상태는 LevelEvent.disabled에 저장되며 여기서 한 번만 해석한다.
    /// </summary>
    internal struct PlanetGaugeEventCommand
    {
        internal bool ApplyAttributeMode;
        internal PlanetGaugeAttributeMode AttributeMode;
        internal bool AttributeEnabled;
        internal bool DisableOtherAttributes;
        internal bool ApplyMultiplier;
        internal float MultiplierPercent;
        internal float RecoveryAmountPercent;
        internal bool AllowOverhealing;
        internal bool ApplyFailureProtection;
        internal bool FailureProtection;
        internal bool ApplyRecoveryCap;
        internal bool RecoveryCapEnabled;
        internal float RecoveryCapPercent;
        internal bool ForceRecoveryCap;
        internal bool HideGaugeBar;
        internal bool HideGaugeValue;
        internal bool HideAttributeText;
        internal bool HideRateToken;
        internal bool HideForceRecoveryVisuals;
        internal bool DisableHudHideAnimation;
        internal PlanetGaugeJudgementDeltas JudgementDeltas;
    }

    internal static class PlanetGaugeValueRules
    {
        internal static float SanitizeMultiplier(float value)
        {
            return SanitizeMinimum(value, 100f, 0f);
        }

        internal static float SanitizeRecoveryCap(float value)
        {
            return SanitizeMinimum(value, 100f, 0.1f);
        }

        internal static float SanitizeRecoveryAmount(float value)
        {
            return SanitizeFinite(value, 0f);
        }

        internal static float SanitizeWarningOffsetAngle(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 0f;
            }

            return Mathf.Min(0f, value);
        }

        internal static float SanitizeWarningPulseBeats(float value)
        {
            return SanitizeMinimum(value, 0.5f, 0.0125f);
        }

        internal static bool IsAmplificationMode(PlanetGaugeAttributeMode mode)
        {
            return mode == PlanetGaugeAttributeMode.AmplifyDecrease
                || mode == PlanetGaugeAttributeMode.AmplifyIncrease
                || mode == PlanetGaugeAttributeMode.AmplifyBoth;
        }

        private static float SanitizeMinimum(
            float value,
            float fallback,
            float minimum)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }

            return Mathf.Max(value, minimum);
        }

        internal static float SanitizeFinite(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? fallback
                : value;
        }
    }

    /// <summary>SetPlanetGauge Float 속성 하나의 저장 키·기본값·보정 규칙.</summary>
    internal sealed class PlanetGaugeFloatRule
    {
        private readonly Func<float, float> sanitize;

        internal PlanetGaugeFloatRule(string key, float defaultValue, Func<float, float> sanitize)
        {
            Key = key;
            Default = defaultValue;
            this.sanitize = sanitize;
        }

        internal string Key { get; }
        internal float Default { get; }

        internal float Sanitize(float value)
        {
            return sanitize(value);
        }

        internal float Read(LevelEvent levelEvent)
        {
            return sanitize(levelEvent.Get<float>(Key, Default));
        }
    }

    /// <summary>
    /// SetPlanetGauge Float 속성 보정의 단일 원본. 에디터 입력 확정, Encode, 이벤트 Decode,
    /// .plgg 가져오기/내보내기가 모두 이 표를 사용한다. 저장 키는 변경하지 않는다.
    /// </summary>
    internal static class PlanetGaugeFloatRules
    {
        internal static readonly PlanetGaugeFloatRule Multiplier = new PlanetGaugeFloatRule(
            PlanetGaugeLevelEventRegistry.MultiplierPercentKey, 100f, PlanetGaugeValueRules.SanitizeMultiplier);
        internal static readonly PlanetGaugeFloatRule RecoveryAmount = new PlanetGaugeFloatRule(
            PlanetGaugeLevelEventRegistry.RecoveryAmountPercentKey, 0f, PlanetGaugeValueRules.SanitizeRecoveryAmount);
        internal static readonly PlanetGaugeFloatRule WarningOffsetAngle = new PlanetGaugeFloatRule(
            PlanetGaugeLevelEventRegistry.WarningOffsetAngleKey, 0f, PlanetGaugeValueRules.SanitizeWarningOffsetAngle);
        internal static readonly PlanetGaugeFloatRule WarningPulseBeats = new PlanetGaugeFloatRule(
            PlanetGaugeLevelEventRegistry.WarningPulseBeatsKey, 0.5f, PlanetGaugeValueRules.SanitizeWarningPulseBeats);
        internal static readonly PlanetGaugeFloatRule RecoveryCap = new PlanetGaugeFloatRule(
            PlanetGaugeLevelEventRegistry.RecoveryCapPercentKey, 100f, PlanetGaugeValueRules.SanitizeRecoveryCap);

        internal static readonly PlanetGaugeFloatRule DeltaXPerfect = Delta(
            PlanetGaugeLevelEventRegistry.DeltaXPerfectKey, GaugeRuntime.PerfectDelta);
        internal static readonly PlanetGaugeFloatRule DeltaPerfect = Delta(
            PlanetGaugeLevelEventRegistry.DeltaPerfectKey, GaugeRuntime.XPlanetGaugePerfectDelta);
        internal static readonly PlanetGaugeFloatRule DeltaEarlyLatePerfect = Delta(
            PlanetGaugeLevelEventRegistry.DeltaEarlyLatePerfectKey, GaugeRuntime.EarlyPerfectDelta);
        internal static readonly PlanetGaugeFloatRule DeltaVeryEarlyLate = Delta(
            PlanetGaugeLevelEventRegistry.DeltaVeryEarlyLateKey, GaugeRuntime.VeryEarlyDelta);
        internal static readonly PlanetGaugeFloatRule DeltaTooEarly = Delta(
            PlanetGaugeLevelEventRegistry.DeltaTooEarlyKey, GaugeRuntime.TooEarlyDelta);
        internal static readonly PlanetGaugeFloatRule DeltaFailOverload = Delta(
            PlanetGaugeLevelEventRegistry.DeltaFailOverloadKey, GaugeRuntime.FailOverloadDelta);
        internal static readonly PlanetGaugeFloatRule DeltaFailMiss = Delta(
            PlanetGaugeLevelEventRegistry.DeltaFailMissKey, GaugeRuntime.FailMissDelta);

        internal static readonly PlanetGaugeFloatRule[] All =
        {
            Multiplier, RecoveryAmount, WarningOffsetAngle, WarningPulseBeats, RecoveryCap,
            DeltaXPerfect, DeltaPerfect, DeltaEarlyLatePerfect, DeltaVeryEarlyLate,
            DeltaTooEarly, DeltaFailOverload, DeltaFailMiss
        };

        internal static PlanetGaugeFloatRule Find(string key)
        {
            for (int index = 0; index < All.Length; index++)
            {
                if (string.Equals(All[index].Key, key, StringComparison.Ordinal))
                {
                    return All[index];
                }
            }

            return null;
        }

        private static PlanetGaugeFloatRule Delta(string key, float defaultValue)
        {
            return new PlanetGaugeFloatRule(
                key,
                defaultValue,
                value => PlanetGaugeValueRules.SanitizeFinite(value, defaultValue));
        }
    }
}
