using System;
using ADOFAI;

namespace PlanetGauge
{
    internal sealed class PlanetGaugeLevelEventEffect : ffxPlusBase
    {
        private PlanetGaugeEventCommand command;

        public override void Decode(LevelEvent levelEvent)
        {
            PlanetGaugeAttributeMode mode = levelEvent.Get<PlanetGaugeAttributeMode>(
                PlanetGaugeLevelEventRegistry.AttributeModeKey,
                PlanetGaugeAttributeMode.Normal);
            if (!Enum.IsDefined(typeof(PlanetGaugeAttributeMode), mode))
            {
                mode = PlanetGaugeAttributeMode.Normal;
            }

            float multiplier = PlanetGaugeFloatRules.Multiplier.Read(levelEvent);
            float recoveryAmount = PlanetGaugeFloatRules.RecoveryAmount.Read(levelEvent);
            bool allowOverhealing = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.AllowOverhealingKey,
                false);
            bool failureProtection = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.FailureProtectionKey,
                true);
            bool recoveryCapEnabled = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.RecoveryCapEnabledKey,
                false);
            float recoveryCap = PlanetGaugeFloatRules.RecoveryCap.Read(levelEvent);
            bool forceRecoveryCap = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.ForceRecoveryCapKey,
                true);
            bool attributeEnabled = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.AttributeEnabledKey,
                true);
            bool disableOtherAttributes = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.DisableOtherAttributesKey,
                false);
            bool applyRecoveryCap = IsPropertyEnabled(
                levelEvent,
                PlanetGaugeLevelEventRegistry.RecoveryCapEnabledKey);
            bool hideGaugeBar = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.HideGaugeBarKey,
                true);
            bool hideGaugeValue = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.HideGaugeValueKey,
                true);
            bool hideAttributeText = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.HideAttributeTextKey,
                true);
            bool hideRateToken = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.HideRateTokenKey,
                true);
            bool hideForceRecoveryVisuals = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.HideForceRecoveryVisualsKey,
                true);
            bool disableHudHideAnimation = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.DisableHudHideAnimationKey,
                false);
            PlanetGaugeJudgementDeltas judgementDeltas = PlanetGaugeJudgementDeltas.Read(levelEvent);

            command = new PlanetGaugeEventCommand
            {
                ApplyAttributeMode = IsPropertyEnabled(
                    levelEvent,
                    PlanetGaugeLevelEventRegistry.AttributeModeKey),
                AttributeMode = mode,
                AttributeEnabled = attributeEnabled,
                DisableOtherAttributes = disableOtherAttributes,
                ApplyMultiplier = IsPropertyEnabled(
                    levelEvent,
                    PlanetGaugeLevelEventRegistry.MultiplierPercentKey),
                MultiplierPercent = multiplier,
                RecoveryAmountPercent = recoveryAmount,
                AllowOverhealing = allowOverhealing,
                ApplyFailureProtection = IsPropertyEnabled(
                    levelEvent,
                    PlanetGaugeLevelEventRegistry.FailureProtectionKey),
                FailureProtection = failureProtection,
                ApplyRecoveryCap = applyRecoveryCap,
                RecoveryCapEnabled = applyRecoveryCap && recoveryCapEnabled,
                RecoveryCapPercent = recoveryCap,
                ForceRecoveryCap = applyRecoveryCap
                    && recoveryCapEnabled
                    && forceRecoveryCap,
                HideGaugeBar = hideGaugeBar,
                HideGaugeValue = hideGaugeValue,
                HideAttributeText = hideAttributeText,
                HideRateToken = hideRateToken,
                HideForceRecoveryVisuals = hideForceRecoveryVisuals,
                DisableHudHideAnimation = disableHudHideAnimation,
                JudgementDeltas = judgementDeltas
            };
        }

        public override void StartEffect(scrPlanet planet)
        {
            try
            {
                GaugeVisualTransitions.CancelWarning(VisualToken);
            }
            catch (Exception exception)
            {
                Main.LogException(
                    "SetPlanetGauge 사전 경고 정리에 실패했지만 이벤트 실행은 계속합니다.",
                    exception);
            }
            if (GaugeRuntime.ShouldHandle())
            {
                GaugeRuntime.ApplyEventSettings(command, floorID);
            }
        }

        internal int VisualToken { get; set; }

        private static bool IsPropertyEnabled(LevelEvent levelEvent, string propertyName)
        {
            return PlanetGaugeEventRegistration.IsPropertyEnabled(levelEvent, propertyName);
        }
    }

    internal sealed class PlanetGaugeWarningLevelEventEffect : ffxPlusBase
    {
        private float recoveryAmount;
        private bool allowOverhealing;
        private float warningPulseBeats;

        internal int VisualToken { get; set; }

        public override void Decode(LevelEvent levelEvent)
        {
            recoveryAmount = PlanetGaugeFloatRules.RecoveryAmount.Read(levelEvent);
            allowOverhealing = levelEvent.Get<bool>(
                PlanetGaugeLevelEventRegistry.AllowOverhealingKey,
                false);
            warningPulseBeats = PlanetGaugeFloatRules.WarningPulseBeats.Read(levelEvent);
        }

        public override void StartEffect(scrPlanet planet)
        {
            if (GaugeRuntime.ShouldHandle())
            {
                try
                {
                    GaugeVisualTransitions.BeginWarning(
                        VisualToken,
                        recoveryAmount,
                        allowOverhealing,
                        warningPulseBeats,
                        crotchet,
                        startTime);
                }
                catch (Exception exception)
                {
                    Main.LogException(
                        "SetPlanetGauge 사전 경고 등록에 실패해 경고 없이 계속합니다.",
                        exception);
                }
            }
        }
    }

}
