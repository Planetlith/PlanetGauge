using System;
using System.Reflection;
using HarmonyLib;
using UnityModManagerNet;


namespace PlanetGauge
{
    /// UMM 진입점 / 활성화·Harmony 패치·필수 API 검사
    public static class Main
    {
        internal const string ModId = "PlanetGauge";

        private static Harmony harmony;
        private static int temporaryMissRecoveryDepth;
        private static bool sightreadGameplayLocked;
        private static UnityModManager.ModEntry currentModEntry;

        public static bool IsEnabled { get; private set; }

        public static bool EditorGaugeEnabled { get; private set; }
        internal static int SightreadMode { get; private set; }
        internal static int LastSightreadMode { get; private set; } = 1;
        internal static bool IsSightreadSelectionLocked { get { return sightreadGameplayLocked; } }
        internal static void SetSightreadGameplayLock(bool locked)
        {
            sightreadGameplayLocked = locked;
            if (locked)
            {
                PlanetGaugeMapSettingsTransfer.ClearMessages();
            }
        }

        internal static PlanetGaugeSettings Settings { get; private set; }

        internal static UnityModManager.ModEntry.ModLogger Logger { get; private set; }

        internal static string ModDirectory { get; private set; }

        internal static string ModVersion { get; private set; }

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            // 여기서는 등록만 / 패치는 모드를 켤 때 적용
            Logger = modEntry.Logger;
            currentModEntry = modEntry;
            ModDirectory = modEntry.Path;
            ModVersion = modEntry.Info == null ? null : modEntry.Info.Version;
            try
            {
                ADOStartup.ModWasAdded(modEntry.Info.Id);
            }
            catch (Exception exception)
            {
                LogException("ADOFAI에 모드 ID를 등록하지 못했습니다.", exception);
            }
            Settings = UnityModManager.ModSettings.Load<PlanetGaugeSettings>(modEntry)
                ?? new PlanetGaugeSettings();
            SightreadMode = 0;
            LastSightreadMode = 1;
            sightreadGameplayLocked = false;
            Settings.InitializeLanguageFromGameIfNeeded();
            Settings.Sanitize();
            modEntry.OnToggle = OnToggle;
            modEntry.OnGUI = OnGui;
            modEntry.OnSaveGUI = OnSaveGui;
            return true;
        }

        private static void OnGui(UnityModManager.ModEntry modEntry)
        {
            if (Settings != null)
            {
                Settings.InitializeLanguageFromGameIfNeeded();
                Settings.DrawGui();
            }
        }

        private static void OnSaveGui(UnityModManager.ModEntry modEntry)
        {
            if (Settings != null)
            {
                Settings.Sanitize();
                Settings.Save(modEntry);
            }
        }

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool enabled)
        {
            try
            {
                if (enabled)
                {
                    Enable(modEntry);
                }
                else
                {
                    Disable();
                }

                return true;
            }
            catch (Exception exception)
            {
                LogException("모드 토글 처리에 실패했습니다.", exception);
                return false;
            }
        }

        private static void Enable(UnityModManager.ModEntry modEntry)
        {
            if (IsEnabled)
            {
                return;
            }

            Settings.InitializeLanguageFromGameIfNeeded();

            ValidateRequiredGameFields();

            // 핵심 패치 대상이 없으면 활성화 취소 / 부가 기능은 각 Prepare에서 개별 비활성화
            harmony = new Harmony(modEntry.Info.Id);
            bool[] eventsWereRegistered = PlanetGaugeEventCatalog.SnapshotRegistered();
            try
            {
                harmony.PatchAll(typeof(Main).Assembly);

                IsEnabled = true;
                EditorGaugeEnabled = false;
                ResetSessionState();
                RuntimeHost.Create();
                GaugeSkinManager.LoadEnabledSettings(Settings);
                GaugeHudFontManager.LoadEnabledSettings(Settings);

                bool alreadyRegistered = PlanetGaugeEventCatalog.AllRegistered();
                if (!PlanetGaugeEventCatalog.TryRegisterAll())
                {
                    Logger.Log(
                        "레벨 이벤트 사전 초기화를 기다립니다. "
                        + "ADOStartup.SetupLevelEventsInfo 완료 후 PlanetGauge 커스텀 이벤트를 등록합니다.");
                }
                else if (!alreadyRegistered)
                {
                    Logger.Log("PlanetGauge 커스텀 이벤트를 즉시 등록했습니다.");
                }
            }
            catch
            {
                IsEnabled = false;
                EditorGaugeEnabled = false;
                sightreadGameplayLocked = false;
                ResetSessionState();
                RuntimeHost.DestroyHost();
                GaugeSkinManager.Dispose();
                GaugeHudFontManager.Dispose();
                harmony.UnpatchAll(harmony.Id);
                harmony = null;
                PlanetGaugeEventCatalog.RollbackExcept(eventsWereRegistered);
                throw;
            }

            Logger.Log("PlanetGauge가 활성화되었습니다.");
        }

        /// Harmony가 확인하지 않는 게임 필드를 활성화 단계에서 미리 검사
        private static void ValidateRequiredGameFields()
        {
            PlanetGaugeFeatures.RequireField(typeof(scnEditor), nameof(scnEditor.buttonNoFail));
            PlanetGaugeFeatures.RequireField(typeof(scrController), nameof(scrController.noFail));
            PlanetGaugeFeatures.RequireField(typeof(scrController), nameof(scrController.noFailInfiniteMargin));
            PlanetGaugeFeatures.RequireField(typeof(scrPlayer), nameof(scrPlayer.failBar));
        }

        private static void Disable()
        {
            if (!IsEnabled)
            {
                return;
            }

            IsEnabled = false;
            EditorGaugeEnabled = false;
            sightreadGameplayLocked = false;
            CaptureApi.ResetForDisable();
            ResetSessionState();
            RuntimeHost.DestroyHost();
            GaugeSkinManager.Dispose();
            GaugeSkinPreview.Dispose();
            GaugeHudFontManager.Dispose();
            PlanetGaugeMapSettingsTransfer.ClearMessages();
            PlanetGaugeConditionalEventRuntime.ClearAll();

            // 레벨·버튼이 아직 참조할 수 있어 이벤트 등록은 유지

            // 다른 모드의 패치는 건드리지 않기
            if (harmony != null)
            {
                harmony.UnpatchAll(harmony.Id);
                harmony = null;
            }

            if (Logger != null)
            {
                Logger.Log("PlanetGauge가 비활성화되었습니다.");
            }
        }

        internal static void BeginEditorSession()
        {
            sightreadGameplayLocked = false;
            EditorGaugeEnabled = false;
            ResetSessionState();
        }

        internal static void SetEditorGaugeEnabled(bool enabled)
        {
            EditorGaugeEnabled = enabled;
            ResetSessionState();
        }

        internal static void ToggleSightreadMode(int mode)
        {
            if (mode < 1 || mode > 3) return;
            SetSightreadMode(SightreadMode == mode ? 0 : mode);
        }

        internal static void SetSightreadMode(int mode)
        {
            if (mode < 0 || mode > 3 || SightreadMode == mode || sightreadGameplayLocked) return;
            SightreadMode = mode;
            if (mode != 0)
            {
                LastSightreadMode = mode;
                // SR을 쓰면 사용법을 아는 것으로 간주
                CompleteEditorGuide();
            }
            GaugeRuntime.NotifySightreadChanged();
        }

        internal static void CompleteEditorGuide()
        {
            if (Settings == null || !Settings.IsEditorGuidePending) return;
            Settings.MarkEditorGuideCompleted();
            TrySaveSettings("첫 사용 안내 완료 상태를 저장하지 못했습니다.");
        }

        internal static void ToggleXPlanetGaugeMode()
        {
            if (sightreadGameplayLocked || Settings == null) return;
            Settings.XPlanetGaugeMode = !Settings.XPlanetGaugeMode;
            TrySaveSettings("X-PlanetGauge 단축키 설정 저장에 실패했습니다.");
        }

        internal static void ToggleNoFailDisableMode()
        {
            if (Settings != null) SetNoFailDisableMode(!Settings.NoFailDisableMode);
        }

        internal static void SetNoFailDisableMode(bool enabled)
        {
            if (sightreadGameplayLocked || Settings == null || Settings.NoFailDisableMode == enabled) return;
            Settings.NoFailDisableMode = enabled;
            // SR과 마찬가지로 사용법을 아는 것으로 간주
            if (enabled) Settings.MarkEditorGuideCompleted();
            TrySaveSettings("No-Fail 해제 설정 저장에 실패했습니다.");
        }

        private static void TrySaveSettings(string failureMessage)
        {
            try
            {
                if (currentModEntry != null) Settings.Save(currentModEntry);
            }
            catch (Exception exception)
            {
                LogException(failureMessage, exception);
            }
        }

        internal static void ResetSessionState()
        {
            temporaryMissRecoveryDepth = 0;
            try
            {
                PlanetGaugeDecorationSkinRuntime.Reset();
            }
            finally
            {
                try
                {
                    GaugeRuntime.Reset();
                }
                finally
                {
                    SwitchChosenPatch.ResetSessionState();
                }
            }
        }

        /// 결과 문자열 생성 중에만 noFail 켜기 / 클리어·저장 판정에는 영향 없음
        [HarmonyPatch]
        private static class DetailedResultsFailureRowsPatch
        {
            private struct ResultsState
            {
                internal scrController Controller;
                internal bool RestoreNoFail;
                internal bool OriginalNoFail;
            }

            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(
                    typeof(DetailedResults),
                    "GenerateResults",
                    new[] { typeof(scrMarginTracker) });
            }

            [HarmonyPrepare]
            private static bool Prepare()
            {
                if (TargetMethod() != null)
                {
                    return true;
                }

                if (Logger != null)
                {
                    Logger.Log(
                        "[경고] 이 게임 버전에는 DetailedResults.GenerateResults 메서드가 없습니다. "
                        + "모드는 계속 실행하지만 결과 화면의 실패 상세 행 보정은 비활성화합니다.");
                }

                return false;
            }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static void Prefix(ref ResultsState __state)
            {
                __state = default(ResultsState);

                if (!GaugeRuntime.ShouldHandle())
                {
                    return;
                }

                scrController controller = scrController.instance;
                if (controller == null || controller.noFail)
                {
                    return;
                }

                // GenerateResults는 noFail일 때만 놓침·과부하 행을 생성
                __state.Controller = controller;
                __state.RestoreNoFail = true;
                __state.OriginalNoFail = controller.noFail;
                controller.noFail = true;
            }

            [HarmonyPostfix]
            private static void Postfix(ref ResultsState __state)
            {
                RestoreNoFail(ref __state);
            }

            [HarmonyFinalizer]
            private static Exception Finalizer(Exception __exception, ref ResultsState __state)
            {
                RestoreNoFail(ref __state);
                return __exception;
            }

            private static void RestoreNoFail(ref ResultsState state)
            {
                if (state.RestoreNoFail && state.Controller != null)
                {
                    state.Controller.noFail = state.OriginalNoFail;
                    state.RestoreNoFail = false;
                }
            }
        }

        /// 놓침 후처리가 멈추지 않게 실행 중에만 noFail 켜기
        [HarmonyPatch(typeof(scrPlayer), "CheckPostHoldFail", typeof(long?))]
        private static class CheckPostHoldFailRecoveryPatch
        {
            private struct RecoveryState
            {
                internal scrController Controller;
                internal bool RestoreNoFail;
                internal bool OriginalNoFail;
            }

            [HarmonyPrefix]
            [HarmonyPriority(Priority.First)]
            private static void Prefix(scrPlayer __instance, ref RecoveryState __state)
            {
                __state = default(RecoveryState);

                if (!GaugeRuntime.IsFailureProtectionActive
                    || GaugeRuntime.Current <= 0f
                    || GaugeRuntime.IsAutoPlay(__instance)
                    || !GaugeRuntime.ShouldHandle(__instance))
                {
                    return;
                }

                scrController controller = scrController.instance;
                if (controller == null || controller.noFail)
                {
                    return;
                }

                __state.Controller = controller;
                __state.RestoreNoFail = true;
                __state.OriginalNoFail = controller.noFail;
                temporaryMissRecoveryDepth++;
                controller.noFail = true;
            }

            [HarmonyPostfix]
            private static void Postfix(ref RecoveryState __state)
            {
                RestoreTemporaryNoFail(ref __state);
            }

            [HarmonyFinalizer]
            private static Exception Finalizer(Exception __exception, ref RecoveryState __state)
            {
                RestoreTemporaryNoFail(ref __state);
                return __exception;
            }

            private static void RestoreTemporaryNoFail(ref RecoveryState state)
            {
                if (!state.RestoreNoFail)
                {
                    return;
                }

                if (state.Controller != null)
                {
                    state.Controller.noFail = state.OriginalNoFail;
                }

                if (temporaryMissRecoveryDepth > 0)
                {
                    temporaryMissRecoveryDepth--;
                }

                state.RestoreNoFail = false;
            }
        }

        internal static bool IsBorrowingNoFail
        {
            get
            {
                return temporaryMissRecoveryDepth > 0
                    || SwitchChosenPatch.IsBorrowingNoFail
                    || PlayerDiePatch.IsBorrowingNoFail;
            }
        }

        internal static bool IsActualNoFail(scrController controller)
        {
            return controller != null && controller.noFail && !IsBorrowingNoFail;
        }

        internal static void LogException(string message, Exception exception)
        {
            if (Logger != null)
            {
                Logger.Error(message + Environment.NewLine + exception);
            }
        }
    }
}
