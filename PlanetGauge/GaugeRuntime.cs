using System;
using UnityEngine;

namespace PlanetGauge
{
    internal static class GaugeRuntime
    {
        internal const float InitialGauge = 100f;
        internal const float MaximumGauge = 100f;
        internal const float NoFailMinimumGauge = 0f;
        internal const float PerfectDelta = 0.1f;
        internal const float XPlanetGaugePerfectDelta = -0.2f;
        internal const float EarlyPerfectDelta = -0.8f;
        internal const float LatePerfectDelta = -0.8f;
        internal const float VeryEarlyDelta = -1.5f;
        internal const float VeryLateDelta = -1.5f;
        internal const float TooEarlyDelta = -3f;
        internal const float FailMissDelta = -6f;
        internal const float FailOverloadDelta = -6f;

        private static bool frozen;
        private static int failureRecoveryDepth;
        private static bool forcingDeath;
        private static bool blindfoldRevealed;
        private static bool runtimeFaulted;
        private static int styleRevision;
        private static int sessionStartFloorId;
        private static bool awaitingInitialVfxScrub;
        private static int initialVfxScrubDepth;
        private static bool deferredHistoricalForceRecoveryCap;
        private static bool levelCompleted;
        private static readonly double[] judgementTotals = new double[8];
        private static double autoTotal;

        internal static double Current { get; private set; } = InitialGauge;
        internal static PlanetGaugeEventSettings EventSettings { get; private set; } = PlanetGaugeEventSettings.Default;
        internal static PlanetGaugeEventSettings EffectiveEventSettings
        {
            get
            {
                PlanetGaugeEventSettings current = EventSettings;
                int mode = Main.SightreadMode;
                bool failureProtection = IsFailureProtectionActive;
                if (mode == 0 && failureProtection == current.FailureProtection) return current;
                return new PlanetGaugeEventSettings(
                    current.RecoveryBlocked,
                    mode == 0
                        ? current.RecoveryRate
                        : new PlanetGaugeRateChannel(true, mode == 3 ? 300f : 200f, PlanetGaugeRateSource.Increase),
                    mode == 0
                        ? current.DamageRate
                        : mode >= 2
                        ? new PlanetGaugeRateChannel(true, 50f, PlanetGaugeRateSource.Decrease)
                        : PlanetGaugeRateChannel.Disabled,
                    current.ConfiguredIncreasePercent, current.ConfiguredDecreasePercent,
                    current.ConfiguredBothPercent, current.BlindfoldEnabled,
                    failureProtection, current.RecoveryCapEnabled,
                    current.RecoveryCapPercent, current.XPlanetGaugeEnabled,
                    current.CustomDeltasEnabled, current.CustomDeltas);
            }
        }
        internal static void NotifySightreadChanged() { styleRevision++; }
        internal static bool IsRecoveringFailure { get { return failureRecoveryDepth > 0; } }
        internal static bool IsForcingDeath { get { return forcingDeath; } }
        internal static bool IsFrozen { get { return frozen; } }
        internal static bool IsLevelCompleted { get { return levelCompleted; } }
        internal static bool IsXPlanetGaugeActive
        {
            get
            {
                return (Main.Settings != null && Main.Settings.XPlanetGaugeMode)
                    || EventSettings.XPlanetGaugeEnabled;
            }
        }
        /// 모드 설정의 No-Fail 해제가 이벤트보다 우선
        internal static bool IsFailureProtectionActive
        {
            get
            {
                return EventSettings.FailureProtection
                    && (Main.Settings == null || !Main.Settings.NoFailDisableMode);
            }
        }
        internal static bool IsBlindfolded
        {
            get { return EventSettings.BlindfoldEnabled && !blindfoldRevealed; }
        }
        internal static bool IsBlindfoldRevealed { get { return blindfoldRevealed; } }
        internal static int FailureRecoveryDepth { get { return failureRecoveryDepth; } }
        internal static int StyleRevision { get { return styleRevision; } }
        internal static double AutoTotal { get { return autoTotal; } }
        internal static float RecoveryMaximum
        {
            get
            {
                return EventSettings.RecoveryCapEnabled
                    ? PlanetGaugeValueRules.SanitizeRecoveryCap(EventSettings.RecoveryCapPercent)
                    : MaximumGauge;
            }
        }

        internal static void Reset()
        {
            Current = InitialGauge;
            frozen = false;
            failureRecoveryDepth = 0;
            forcingDeath = false;
            blindfoldRevealed = false;
            runtimeFaulted = false;
            sessionStartFloorId = 0;
            awaitingInitialVfxScrub = false;
            initialVfxScrubDepth = 0;
            deferredHistoricalForceRecoveryCap = false;
            levelCompleted = false;
            EventSettings = PlanetGaugeEventSettings.Default;
            Array.Clear(judgementTotals, 0, judgementTotals.Length);
            autoTotal = 0d;
            GaugeVisualTransitions.Reset();
            GaugeHudVisibilityTransitions.Reset();
            PlanetGaugeConditionalEventRuntime.ResetSession();
            styleRevision++;
        }

        internal static void PrepareSessionStart(int floorId)
        {
            sessionStartFloorId = floorId > 0 ? floorId : 0;
            awaitingInitialVfxScrub = sessionStartFloorId > 0;
            initialVfxScrubDepth = 0;
            deferredHistoricalForceRecoveryCap = false;
        }

        internal static bool TryBeginInitialVfxScrub()
        {
            if (!awaitingInitialVfxScrub && initialVfxScrubDepth <= 0)
            {
                return false;
            }

            if (initialVfxScrubDepth == 0)
            {
                awaitingInitialVfxScrub = false;
                deferredHistoricalForceRecoveryCap = false;
            }

            initialVfxScrubDepth++;
            return true;
        }

        internal static void EndInitialVfxScrub(bool applyDeferredCap)
        {
            if (initialVfxScrubDepth <= 0)
            {
                deferredHistoricalForceRecoveryCap = false;
                return;
            }

            initialVfxScrubDepth--;
            if (initialVfxScrubDepth > 0)
            {
                return;
            }

            if (applyDeferredCap
                && deferredHistoricalForceRecoveryCap
                && EventSettings.RecoveryCapEnabled
                && Current > EventSettings.RecoveryCapPercent)
            {
                Current = EventSettings.RecoveryCapPercent;
            }

            deferredHistoricalForceRecoveryCap = false;
        }

        internal static void CancelSessionStartRestore()
        {
            sessionStartFloorId = 0;
            awaitingInitialVfxScrub = false;
            initialVfxScrubDepth = 0;
            deferredHistoricalForceRecoveryCap = false;
        }

        internal static void ApplyEventSettings(
            PlanetGaugeEventCommand command,
            int effectFloorId = -1)
        {
            bool historicalEvent = effectFloorId >= 0
                && effectFloorId < sessionStartFloorId;
            PlanetGaugeEventSettings current = EventSettings;
            bool recoveryBlocked = current.RecoveryBlocked;
            PlanetGaugeRateChannel recoveryRate = current.RecoveryRate;
            PlanetGaugeRateChannel damageRate = current.DamageRate;
            float configuredIncrease = current.ConfiguredIncreasePercent;
            float configuredDecrease = current.ConfiguredDecreasePercent;
            float configuredBoth = current.ConfiguredBothPercent;
            bool blindfoldEnabled = current.BlindfoldEnabled;
            bool xPlanetGaugeEnabled = current.XPlanetGaugeEnabled;
            bool customDeltasEnabled = current.CustomDeltasEnabled;
            PlanetGaugeJudgementDeltas customDeltas = current.CustomDeltas;

            if (command.ApplyMultiplier)
            {
                float value = PlanetGaugeValueRules.SanitizeMultiplier(command.MultiplierPercent);
                switch (command.AttributeMode)
                {
                    case PlanetGaugeAttributeMode.AmplifyIncrease: configuredIncrease = value; break;
                    case PlanetGaugeAttributeMode.AmplifyDecrease: configuredDecrease = value; break;
                    case PlanetGaugeAttributeMode.AmplifyBoth: configuredBoth = value; break;
                }
            }

            if (command.ApplyAttributeMode)
            {
                if (command.DisableOtherAttributes)
                {
                    recoveryBlocked = false;
                    recoveryRate = PlanetGaugeRateChannel.Disabled;
                    damageRate = PlanetGaugeRateChannel.Disabled;
                    blindfoldEnabled = false;
                    xPlanetGaugeEnabled = false;
                    customDeltasEnabled = false;
                    customDeltas = PlanetGaugeJudgementDeltas.Default;
                    GaugeHudVisibilityTransitions.RevealAll();
                }

                switch (command.AttributeMode)
                {
                    case PlanetGaugeAttributeMode.BlockRecovery:
                        recoveryBlocked = command.AttributeEnabled;
                        break;
                    case PlanetGaugeAttributeMode.AmplifyIncrease:
                        recoveryRate = command.AttributeEnabled
                            ? new PlanetGaugeRateChannel(true, configuredIncrease, PlanetGaugeRateSource.Increase)
                            : PlanetGaugeRateChannel.Disabled;
                        break;
                    case PlanetGaugeAttributeMode.AmplifyDecrease:
                        damageRate = command.AttributeEnabled
                            ? new PlanetGaugeRateChannel(true, configuredDecrease, PlanetGaugeRateSource.Decrease)
                            : PlanetGaugeRateChannel.Disabled;
                        break;
                    case PlanetGaugeAttributeMode.AmplifyBoth:
                        PlanetGaugeRateChannel both = command.AttributeEnabled
                            ? new PlanetGaugeRateChannel(true, configuredBoth, PlanetGaugeRateSource.Both)
                            : PlanetGaugeRateChannel.Disabled;
                        recoveryRate = both;
                        damageRate = both;
                        break;
                    case PlanetGaugeAttributeMode.Blindfold:
                        blindfoldEnabled = command.AttributeEnabled;
                        break;
                    case PlanetGaugeAttributeMode.HideGaugeHud:
                        GaugeHudVisibilityTransitions.Apply(command);
                        break;
                    case PlanetGaugeAttributeMode.XPlanetGauge:
                        xPlanetGaugeEnabled = command.AttributeEnabled;
                        break;
                    case PlanetGaugeAttributeMode.AdjustJudgementDelta:
                        customDeltasEnabled = command.AttributeEnabled;
                        customDeltas = command.AttributeEnabled
                            ? command.JudgementDeltas
                            : PlanetGaugeJudgementDeltas.Default;
                        break;
                }
            }

            bool failureProtection = command.ApplyFailureProtection ? command.FailureProtection : current.FailureProtection;
            bool recoveryCapEnabled = command.ApplyRecoveryCap ? command.RecoveryCapEnabled : current.RecoveryCapEnabled;
            float recoveryCapPercent = command.ApplyRecoveryCap
                ? PlanetGaugeValueRules.SanitizeRecoveryCap(command.RecoveryCapPercent)
                : current.RecoveryCapPercent;
            PlanetGaugeEventSettings nextSettings = new PlanetGaugeEventSettings(
                recoveryBlocked, recoveryRate, damageRate,
                configuredIncrease, configuredDecrease, configuredBoth,
                blindfoldEnabled,
                failureProtection, recoveryCapEnabled, recoveryCapPercent,
                xPlanetGaugeEnabled,
                customDeltasEnabled, customDeltas);
            EventSettings = nextSettings;
            if (HasVisualStyleChanged(current, nextSettings))
            {
                styleRevision++;
            }

            if (initialVfxScrubDepth > 0 && command.ApplyRecoveryCap)
            {
                // 과거 상한의 즉시 적용은 시작 상태 확정 후 한 번만 평가 / 이후 이벤트가 덮으면 보류 취소
                deferredHistoricalForceRecoveryCap = historicalEvent && command.ForceRecoveryCap;
            }

            if (!historicalEvent
                && command.ForceRecoveryCap
                && recoveryCapEnabled
                && Current > recoveryCapPercent)
            {
                double beforeCap = Current;
                Current = recoveryCapPercent;
                PlanetGaugeConditionalEventRuntime.OnGaugeChanged(
                    beforeCap,
                    Current,
                    initialVfxScrubDepth > 0);
            }

            if (command.ApplyAttributeMode
                && command.AttributeMode == PlanetGaugeAttributeMode.ForceRecovery
                && !(historicalEvent && command.RecoveryAmountPercent < 0f))
            {
                double before = Current;
                bool shouldDie = ApplyForcedRecovery(
                    command.RecoveryAmountPercent,
                    command.AllowOverhealing);
                try
                {
                    GaugeVisualTransitions.AddForceTransition((float)(Current - before));
                }
                catch (Exception exception)
                {
                    // 표시가 실패해도 체력·사망 처리는 계속 진행
                    Main.LogException(
                        "ForceRecovery 표시 전환 등록에 실패해 즉시 표시로 계속합니다.",
                        exception);
                }
                if (shouldDie)
                {
                    scrController controller = scrController.instance;
                    ForceDie(controller == null ? null : controller.playerOne);
                }
            }
        }

        internal static bool ShouldHandle(scrPlayer player = null)
        {
            if (!Main.IsEnabled || runtimeFaulted || !Main.EditorGaugeEnabled)
            {
                return false;
            }

            scnEditor editor = scnEditor.instance;
            scrController controller = scrController.instance;
            if (editor == null || controller == null || controller.paused
                || !controller.gameworld || scrPlayerManager.playerCount != 1)
            {
                return false;
            }

            return player == null || controller.playerOne == player;
        }

        internal static bool IsGameplayContext(bool allowPaused)
        {
            scrController controller = scrController.instance;
            return Main.IsEnabled && Main.EditorGaugeEnabled && scnEditor.instance != null
                && controller != null && controller.gameworld
                && (allowPaused || !controller.paused)
                && scrPlayerManager.playerCount == 1;
        }

        internal static bool IsAutoPlay(scrPlayer player = null)
        {
            if (RDC.auto)
            {
                return true;
            }

            scrController controller = scrController.instance;
            scrPlayer targetPlayer = player ?? (controller == null ? null : controller.playerOne);
            return targetPlayer != null && targetPlayer.auto;
        }

        internal static bool ApplyJudgement(HitMargin judgement)
        {
            if (!ShouldHandle() || IsAutoPlay())
            {
                return false;
            }

            if (frozen)
            {
                return scrController.instance != null && !Main.IsActualNoFail(scrController.instance) && Current <= 0f;
            }

            scrController controller = scrController.instance;
            if (IsFailureJudgement(judgement)
                && !IsFailureProtectionActive
                && controller != null
                && Main.IsActualNoFail(controller))
            {
                ApplyProtectedFailureGaugeDeath(judgement);
                return false;
            }

            if (IsFailureJudgement(judgement) && !IsFailureProtectionActive
                && (controller == null || !Main.IsActualNoFail(controller)))
            {
                RevealBlindfold();
                return true;
            }

            double delta;
            return TryGetDelta(judgement, out delta) && ApplyDelta(delta, judgement, false);
        }

        internal static void ApplyAutomaticRecovery()
        {
            if (ShouldHandle() && !frozen)
            {
                ApplyDelta(PerfectDelta, HitMargin.Auto, true);
            }
        }

        internal static double GetJudgementTotal(HitMargin judgement)
        {
            int index = GetTotalIndex(judgement);
            return index < 0 ? 0d : judgementTotals[index];
        }

        private static bool ApplyDelta(double rawDelta, HitMargin judgement, bool automatic)
        {
            double previous = Current;
            bool depleted;
            bool shouldDie;
            double value = ResolveNext(StepTowards(TransformDelta(rawDelta), RecoveryMaximum), out depleted, out shouldDie);

            double actual = value - previous;
            if (automatic)
            {
                autoTotal += actual;
            }
            else
            {
                int index = GetTotalIndex(judgement);
                if (index >= 0) judgementTotals[index] += actual;
            }

            SetGauge(value, depleted);
            return shouldDie;
        }

        private static bool ApplyForcedRecovery(float amount, bool allowOverhealing)
        {
            double next;
            if (!TryGetForcedRecoveryNext(amount, allowOverhealing, out next))
            {
                return false;
            }

            bool depleted;
            bool shouldDie;
            double value = ResolveNext(next, out depleted, out shouldDie);
            SetGauge(value, depleted);
            return shouldDie;
        }

        private static void ApplyProtectedFailureGaugeDeath(HitMargin judgement)
        {
            int index = GetTotalIndex(judgement);
            if (index >= 0)
            {
                judgementTotals[index] -= Current;
            }

            // 실제 노페일에서 보호 없는 실패는 최소값이 아닌 0으로 동결
            SetGauge(0d, true);
        }

        internal static float PreviewForcedRecovery(float amount, bool allowOverhealing)
        {
            double next;
            if (!TryGetForcedRecoveryNext(amount, allowOverhealing, out next))
            {
                return (float)Current;
            }

            bool depleted;
            bool shouldDie;
            return (float)ResolveNext(next, out depleted, out shouldDie);
        }

        private static bool TryGetForcedRecoveryNext(float amount, bool allowOverhealing, out double next)
        {
            next = Current;
            if (frozen)
            {
                return false;
            }

            double delta = PlanetGaugeValueRules.SanitizeRecoveryAmount(amount);
            if (Mathf.Approximately((float)delta, 0f))
            {
                return false;
            }

            next = StepTowards(delta, GetForcedRecoveryMaximum(allowOverhealing));
            return true;
        }

        private static double StepTowards(double delta, double maximum)
        {
            if (delta > 0d)
            {
                return Current >= maximum ? Current : Math.Min(maximum, Current + delta);
            }

            return Current + delta;
        }

        /// 0 이하면 소진(depleted) / 노페일이면 최소값 유지, 아니면 사망(shouldDie)
        private static double ResolveNext(double next, out bool depleted, out bool shouldDie)
        {
            depleted = next <= 0d;
            shouldDie = false;
            if (!depleted)
            {
                return next;
            }

            scrController controller = scrController.instance;
            if (controller != null && Main.IsActualNoFail(controller))
            {
                return Math.Max(NoFailMinimumGauge, next);
            }

            shouldDie = true;
            return 0d;
        }

        /// 체력 변경은 반드시 이 함수를 거치기
        private static void SetGauge(double value, bool depleted)
        {
            double previous = Current;
            Current = value;
            if (depleted)
            {
                frozen = true;
                RevealBlindfold();
            }

            PlanetGaugeConditionalEventRuntime.OnGaugeChanged(
                previous,
                Current,
                initialVfxScrubDepth > 0);
        }

        private static double GetForcedRecoveryMaximum(bool allowOverhealing)
        {
            if (EventSettings.RecoveryCapEnabled)
            {
                return RecoveryMaximum;
            }

            return allowOverhealing ? float.MaxValue : MaximumGauge;
        }

        internal static void RevealBlindfold()
        {
            if (EventSettings.BlindfoldEnabled && !blindfoldRevealed)
            {
                blindfoldRevealed = true;
                styleRevision++;
            }
        }

        internal static void DisableBlindfoldForLevelCompletion()
        {
            if (!EventSettings.BlindfoldEnabled)
            {
                return;
            }

            ApplyEventSettings(new PlanetGaugeEventCommand
            {
                ApplyAttributeMode = true,
                AttributeMode = PlanetGaugeAttributeMode.Blindfold,
                AttributeEnabled = false
            });
        }
        internal static void MarkLevelCompleted() { levelCompleted = true; }
        internal static void BeginFailureRecovery() { failureRecoveryDepth++; }
        internal static void EndFailureRecovery() { if (failureRecoveryDepth > 0) failureRecoveryDepth--; }

        internal static void ForceDie(scrPlayer player)
        {
            if (player == null || forcingDeath) return;
            forcingDeath = true;
            try
            {
                player.Die();
            }
            catch (Exception exception)
            {
                Main.LogException("게이지 소진 후 scrPlayer.Die 호출에 실패했습니다.", exception);
                // Die가 중간에 실패했을 수 있으므로 재시도 금지
                runtimeFaulted = true;
            }
            finally
            {
                forcingDeath = false;
            }
        }

        internal static double ComputeEffectiveDelta(
            HitMargin judgement,
            PlanetGaugeEventSettings settings,
            bool xPlanetGaugeActive)
        {
            double rawDelta;
            if (!TryGetRawDelta(judgement, settings, xPlanetGaugeActive, out rawDelta))
            {
                return 0d;
            }

            return TransformDeltaWithSettings(rawDelta, settings);
        }

        private static bool TryGetDelta(HitMargin judgement, out double delta)
        {
            return TryGetRawDelta(judgement, EffectiveEventSettings, IsXPlanetGaugeActive, out delta);
        }

        private static bool TryGetRawDelta(
            HitMargin judgement,
            PlanetGaugeEventSettings settings,
            bool xPlanetGaugeActive,
            out double delta)
        {
            bool custom = settings.CustomDeltasEnabled;
            PlanetGaugeJudgementDeltas customDeltas = settings.CustomDeltas;
            switch (judgement)
            {
                case HitMargin.PerfectMinus:
                case HitMargin.PerfectPlus:
                    if (xPlanetGaugeActive)
                    {
                        delta = custom ? customDeltas.Perfect : XPlanetGaugePerfectDelta;
                    }
                    else
                    {
                        delta = custom ? customDeltas.XPerfect : PerfectDelta;
                    }
                    return true;
                case HitMargin.XPerfect: delta = custom ? customDeltas.XPerfect : PerfectDelta; return true;
                case HitMargin.EarlyPerfect: delta = custom ? customDeltas.EarlyLatePerfect : EarlyPerfectDelta; return true;
                case HitMargin.LatePerfect: delta = custom ? customDeltas.EarlyLatePerfect : LatePerfectDelta; return true;
                case HitMargin.VeryEarly: delta = custom ? customDeltas.VeryEarlyLate : VeryEarlyDelta; return true;
                case HitMargin.VeryLate: delta = custom ? customDeltas.VeryEarlyLate : VeryLateDelta; return true;
                case HitMargin.TooEarly: delta = custom ? customDeltas.TooEarly : TooEarlyDelta; return true;
                case HitMargin.FailMiss: delta = custom ? customDeltas.FailMiss : FailMissDelta; return true;
                case HitMargin.FailOverload: delta = custom ? customDeltas.FailOverload : FailOverloadDelta; return true;
                default: delta = 0d; return false;
            }
        }

        private static double TransformDelta(double delta)
        {
            return TransformDeltaWithSettings(delta, EffectiveEventSettings);
        }

        private static double TransformDeltaWithSettings(double delta, PlanetGaugeEventSettings settings)
        {
            if (delta > 0d)
            {
                if (settings.RecoveryBlocked) return 0d;
                return settings.RecoveryRate.Enabled ? delta * settings.RecoveryRate.Percent / 100d : delta;
            }
            return delta < 0d && settings.DamageRate.Enabled ? delta * settings.DamageRate.Percent / 100d : delta;
        }

        private static int GetTotalIndex(HitMargin judgement)
        {
            switch (judgement)
            {
                case HitMargin.TooEarly: return 0;
                case HitMargin.VeryEarly: return 1;
                case HitMargin.EarlyPerfect: return 2;
                case HitMargin.PerfectMinus:
                case HitMargin.XPerfect:
                case HitMargin.PerfectPlus:
                    return 3;
                case HitMargin.LatePerfect: return 4;
                case HitMargin.VeryLate: return 5;
                case HitMargin.FailMiss: return 6;
                case HitMargin.FailOverload: return 7;
                default: return -1;
            }
        }

        private static bool IsFailureJudgement(HitMargin judgement)
        {
            return judgement == HitMargin.FailMiss || judgement == HitMargin.FailOverload;
        }

        internal static bool HasVisualStyleChanged(
            PlanetGaugeEventSettings previous,
            PlanetGaugeEventSettings next)
        {
            return previous.RecoveryBlocked != next.RecoveryBlocked
                || previous.XPlanetGaugeEnabled != next.XPlanetGaugeEnabled
                || previous.CustomDeltasEnabled != next.CustomDeltasEnabled
                || (next.CustomDeltasEnabled && !previous.CustomDeltas.EqualsApproximate(next.CustomDeltas))
                || previous.BlindfoldEnabled != next.BlindfoldEnabled
                || previous.FailureProtection != next.FailureProtection
                || previous.RecoveryCapEnabled != next.RecoveryCapEnabled
                || (next.RecoveryCapEnabled
                    && previous.RecoveryCapPercent != next.RecoveryCapPercent)
                || !ChannelsEqual(previous.RecoveryRate, next.RecoveryRate)
                || !ChannelsEqual(previous.DamageRate, next.DamageRate);
        }

        private static bool ChannelsEqual(
            PlanetGaugeRateChannel left,
            PlanetGaugeRateChannel right)
        {
            return left.Enabled == right.Enabled
                && left.Source == right.Source
                && (left.Percent <= 0f) == (right.Percent <= 0f)
                && Mathf.Approximately(left.Percent, right.Percent);
        }
    }
}
