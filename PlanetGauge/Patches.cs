using System;
using HarmonyLib;

namespace PlanetGauge
{
    [HarmonyPatch(typeof(scnEditor), nameof(scnEditor.Play))]
    internal static class EditorPlayPatch
    {
        private static void Prefix(ref bool __state)
        {
            __state = Main.IsEnabled;
            if (__state) Main.SetSightreadGameplayLock(true);
            if (Main.IsEnabled && Main.EditorGaugeEnabled)
            {
                Main.ResetSessionState();
            }
        }

        private static Exception Finalizer(Exception __exception, ref bool __state)
        {
            if (__state && __exception != null)
                Main.SetSightreadGameplayLock(false);
            return __exception;
        }
    }

    // 재생 준비 중 과거 효과가 다시 실행되므로 실제 시작 타일 보존
    [HarmonyPatch(typeof(scnGame), nameof(scnGame.Play), typeof(int), typeof(bool))]
    internal static class GamePlayStartFloorPatch
    {
        private static void Prefix(int seqID, ref bool __state)
        {
            __state = false;
            if (Main.IsEnabled && Main.EditorGaugeEnabled)
            {
                GaugeRuntime.PrepareSessionStart(seqID);
                __state = true;
            }
        }

        private static Exception Finalizer(Exception __exception, ref bool __state)
        {
            if (__state && __exception != null)
            {
                GaugeRuntime.CancelSessionStartRestore();
                __state = false;
            }

            return __exception;
        }
    }

    // WaitForStartCo가 과거 효과를 실행하는 구간
    [HarmonyPatch(typeof(scrVfxPlus), nameof(scrVfxPlus.ScrubToTime), typeof(float))]
    internal static class InitialVfxScrubPatch
    {
        private static void Prefix(ref bool __state)
        {
            __state = Main.IsEnabled
                && Main.EditorGaugeEnabled
                && GaugeRuntime.TryBeginInitialVfxScrub();
        }

        private static void Postfix(ref bool __state)
        {
            FinishScrub(ref __state, true);
        }

        private static Exception Finalizer(Exception __exception, ref bool __state)
        {
            FinishScrub(ref __state, false);
            return __exception;
        }

        private static void FinishScrub(ref bool state, bool applyDeferredCap)
        {
            if (state)
            {
                GaugeRuntime.EndInitialVfxScrub(applyDeferredCap);
                state = false;
            }
        }
    }

    // 공용 단축키를 누른 동안 동작 키가 길 생성 키로도 처리되지 않게 막음
    [HarmonyPatch(
        typeof(scnEditor),
        nameof(scnEditor.CreateFloorWithCharOrAngle),
        typeof(float),
        typeof(char),
        typeof(bool),
        typeof(bool))]
    internal static class EditorFloorCreationPatch
    {
        private static bool Prepare()
        {
            return PlanetGaugeFeatures.EditorFloorLock;
        }

        private static bool Prefix()
        {
            return !Main.IsEnabled || !RuntimeHost.AreCommonKeysHeld();
        }
    }

    [HarmonyPatch(typeof(scnEditor), nameof(scnEditor.SwitchToEditMode))]
    internal static class EditorSwitchToEditModePatch
    {
        private static void Postfix()
        {
            Main.SetSightreadGameplayLock(false);
            if (Main.IsEnabled && Main.EditorGaugeEnabled)
            {
                Main.ResetSessionState();
                RuntimeHost.ResetDebugVisibility();
            }
        }
    }

    [HarmonyPatch(typeof(scrController), nameof(scrController.Restart))]
    internal static class ControllerRestartPatch
    {
        private static void Prefix()
        {
            if (GaugeRuntime.IsGameplayContext(true))
            {
                Main.ResetSessionState();
            }
        }
    }

    [HarmonyPatch(typeof(scrController), nameof(scrController.ResetCustomLevel))]
    internal static class ResetCustomLevelPatch
    {
        private static void Prefix()
        {
            if (GaugeRuntime.IsGameplayContext(true))
            {
                Main.ResetSessionState();
            }
        }
    }

    [HarmonyPatch(
        typeof(scrController),
        nameof(scrController.OnLandOnPortal),
        typeof(scrPlanet),
        typeof(Portal),
        typeof(string))]
    internal static class ControllerLandOnPortalPatch
    {
        private static void Prefix()
        {
            if (GaugeRuntime.ShouldHandle())
            {
                // 결과 저장 전에 HUD 상태 확정 + Blindfold 해제
                GaugeRuntime.MarkLevelCompleted();
                GaugeRuntime.DisableBlindfoldForLevelCompletion();
            }
        }
    }

    /// 바닐라 최종 판정을 게이지에 반영 / 실패 피해는 Die에서만 처리
    [HarmonyPatch(typeof(scrPlanet), nameof(scrPlanet.SwitchChosen), typeof(long?))]
    internal static class SwitchChosenPatch
    {
        private static int temporaryNoFailDepth;

        private struct SwitchState
        {
            // __state는 같은 호출의 Prefix/Postfix 사이에서만 전달됨
            internal bool Track;
            internal scrPlayer Player;
            internal VanillaJudgementObservation.Token Observation;
            internal bool TrackAutomaticRecovery;
            internal scrController TemporaryNoFailController;
            internal bool RestoreTemporaryNoFail;
            internal bool OriginalNoFail;
            internal bool TemporaryNoFailStarted;
        }

        private static void Prefix(
            scrPlanet __instance,
            ref SwitchState __state)
        {
            __state = default(SwitchState);

            if (__instance == null
                || __instance.player == null
                || GaugeRuntime.IsRecoveringFailure
                || !GaugeRuntime.ShouldHandle(__instance.player))
            {
                return;
            }

            scrController controller = scrController.instance;
            scrConductor conductor = scrConductor.instance;
            PlanetarySystem planetarySystem = __instance.planetarySystem;
            scrFloor currentFloor = __instance.currfloor;
            if (controller == null
                || conductor == null
                || planetarySystem == null
                || currentFloor == null
                || controller.noFailInfiniteMargin)
            {
                return;
            }

            scrFloor nextFloor = currentFloor.nextfloor;
            bool autoFloor = nextFloor != null && nextFloor.auto;
            if (GaugeRuntime.IsAutoPlay(__instance.player) || autoFloor)
            {
                __state.TrackAutomaticRecovery = true;
                __state.Player = __instance.player;
                return;
            }

            if (__instance.player != null && __instance.player.midspinInfiniteMargin)
            {
                return;
            }

            __state.Track = true;
            __state.Player = __instance.player;
            __state.Observation = VanillaJudgementObservation.Begin(__instance.player.marginTracker);
            if (!controller.noFail
                && GaugeRuntime.IsFailureProtectionActive
                && GaugeRuntime.Current > 0f)
            {
                // 원본은 무적모드 분기를 타게 하고, PG 차감은 실제 noFail 복원 후 처리
                __state.TemporaryNoFailController = controller;
                __state.RestoreTemporaryNoFail = true;
                __state.OriginalNoFail = controller.noFail;
                __state.TemporaryNoFailStarted = true;
                temporaryNoFailDepth++;
                controller.noFail = true;
            }
        }

        private static void Postfix(
            scrPlanet __instance,
            scrPlanet __result,
            ref SwitchState __state)
        {
            RestoreTemporaryNoFail(ref __state);
            HitMargin? judgement = VanillaJudgementObservation.End(ref __state.Observation);

            if (__state.TrackAutomaticRecovery
                && __state.Player != null
                && __result != null
                && __result != __instance
                && GaugeRuntime.ShouldHandle(__state.Player))
            {
                // 자동 플레이·Auto 타일은 항상 회복 / BlockRecovery·배율·상한은 동일 적용
                GaugeRuntime.ApplyAutomaticRecovery();
                return;
            }

            if (!__state.Track
                || __state.Player == null
                || GaugeRuntime.IsAutoPlay(__state.Player)
                || !GaugeRuntime.ShouldHandle(__state.Player))
            {
                return;
            }

            if (judgement.HasValue && GaugeRuntime.ApplyJudgement(judgement.Value))
            {
                GaugeRuntime.ForceDie(__state.Player);
            }
        }

        private static Exception Finalizer(Exception __exception, ref SwitchState __state)
        {
            RestoreTemporaryNoFail(ref __state);
            VanillaJudgementObservation.End(ref __state.Observation);
            return __exception;
        }

        internal static bool IsBorrowingNoFail
        {
            get { return temporaryNoFailDepth > 0; }
        }

        internal static void ResetSessionState()
        {
            temporaryNoFailDepth = 0;
            PlayerDiePatch.ResetSessionState();
            VanillaJudgementObservation.Reset();
        }

        private static void RestoreTemporaryNoFail(ref SwitchState state)
        {
            if (state.RestoreTemporaryNoFail
                && state.TemporaryNoFailController != null)
            {
                state.TemporaryNoFailController.noFail = state.OriginalNoFail;
                state.RestoreTemporaryNoFail = false;
            }

            if (state.TemporaryNoFailStarted)
            {
                if (temporaryNoFailDepth > 0)
                {
                    temporaryNoFailDepth--;
                }

                state.TemporaryNoFailStarted = false;
            }
        }

    }

    [HarmonyPatch(typeof(scrMarginTracker), nameof(scrMarginTracker.AddHit), typeof(HitMargin))]
    internal static class VanillaMarginRecordedPatch
    {
        private static void Postfix(scrMarginTracker __instance, HitMargin hit)
        {
            if (Main.IsEnabled && !GaugeRuntime.IsRecoveringFailure)
                VanillaJudgementObservation.Record(__instance, hit);
        }
    }

    /// 사망 요청을 게이지 차감으로 변환 / 게이지가 남으면 noFail 복구 경로 사용
    [HarmonyPatch(typeof(scrPlayer), nameof(scrPlayer.Die))]
    internal static class PlayerDiePatch
    {
        private static int temporaryNoFailDepth;

        internal static bool IsBorrowingNoFail { get { return temporaryNoFailDepth > 0; } }
        internal static void ResetSessionState() { temporaryNoFailDepth = 0; }

        private struct DieState
        {
            internal bool RestoreNoFail;
            internal bool RecoveryStarted;
            internal bool OriginalNoFail;
            internal bool BorrowStarted;
            internal scrController Controller;
        }

        private static void Prefix(
            scrPlayer __instance,
            bool overload,
            bool multipress,
            string failMessage,
            bool hitbox,
            ref DieState __state)
        {
            __state = default(DieState);

            if (!GaugeRuntime.ShouldHandle(__instance)
                || (GaugeRuntime.IsRecoveringFailure && !GaugeRuntime.IsForcingDeath && !hitbox))
                return;

            scrController controller = scrController.instance;
            if (controller == null) return;

            // 외부 noFail 보존·복원을 한 패치에서 처리해 실행 순서 의존 제거
            __state.Controller = controller;
            __state.OriginalNoFail = controller.noFail;
            __state.RestoreNoFail = true;
            if (Main.IsBorrowingNoFail) controller.noFail = false;

            if (hitbox) GaugeRuntime.RevealBlindfold();
            if (GaugeRuntime.IsForcingDeath || hitbox || GaugeRuntime.IsAutoPlay(__instance))
                return;

            // 실패 판정 표시·fail-bar는 차감하지 않고 실제 Die 요청만 처리
            bool shouldDie = GaugeRuntime.ApplyJudgement(overload
                ? HitMargin.FailOverload
                : HitMargin.FailMiss);
            VanillaJudgementObservation.MarkFailureHandled();

            if (shouldDie) return;

            // 실제 무적과 PG 보호 모두 원본 복구 Hit 사용
            if (!controller.noFail)
            {
                temporaryNoFailDepth++;
                __state.BorrowStarted = true;
            }
            controller.noFail = true;
            __state.RecoveryStarted = true;
            GaugeRuntime.BeginFailureRecovery();
        }

        private static void Postfix(ref DieState __state)
        {
            RestoreTemporaryNoFail(ref __state);
        }

        private static Exception Finalizer(Exception __exception, ref DieState __state)
        {
            RestoreTemporaryNoFail(ref __state);
            return __exception;
        }

        private static void RestoreTemporaryNoFail(ref DieState state)
        {
            // Postfix와 Finalizer에서 중복 호출돼도 안전해야 함
            if (state.RestoreNoFail && state.Controller != null)
            {
                state.Controller.noFail = state.OriginalNoFail;
                state.RestoreNoFail = false;
            }

            if (state.RecoveryStarted)
            {
                GaugeRuntime.EndFailureRecovery();
                state.RecoveryStarted = false;
            }

            if (state.BorrowStarted)
            {
                if (temporaryNoFailDepth > 0) temporaryNoFailDepth--;
                state.BorrowStarted = false;
            }
        }
    }
}
