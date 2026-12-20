using UnityEngine;

namespace PlanetGauge
{
    /// 모드 UI 갱신용 영구 호스트 / 장면이 바뀌어도 하나만 유지
    internal sealed class RuntimeHost : MonoBehaviour
    {
        private static RuntimeHost instance;

        private scnEditor observedEditor;
        private MainGaugeHud mainGaugeHud;
        private GaugeDebugHud debugHud;
        private bool debugShortcutWasHeld;
        private bool xShortcutWasHeld;
        private bool noFailShortcutWasHeld;
        private readonly bool[] sightreadShortcutWasHeld = new bool[3];

        internal static void Create()
        {
            // 중복 생성 방지
            if (instance != null)
            {
                return;
            }

            GameObject hostObject = new GameObject("PlanetGauge.RuntimeHost");
            instance = hostObject.AddComponent<RuntimeHost>();
            DontDestroyOnLoad(hostObject);
        }

        internal static void DestroyHost()
        {
            if (instance == null)
            {
                EditorGaugeButton.Destroy();
                return;
            }

            Destroy(instance.gameObject);
            instance = null;
        }

        internal static Canvas MainHudCanvas
        {
            get
            {
                return instance != null && instance.mainGaugeHud != null
                    ? instance.mainGaugeHud.GetOrCreateCanvas()
                    : null;
            }
        }

        internal static void ResetDebugVisibility()
        {
            if (instance != null && instance.debugHud != null)
            {
                instance.debugHud.ResetVisibility();
            }
        }

        private void Awake()
        {
            mainGaugeHud = new MainGaugeHud();
            debugHud = new GaugeDebugHud();
        }

        private void Update()
        {
            // HUD 전환은 GaugeClock 기준 / 녹화 중엔 녹화기 시간
            GaugeVisualTransitions.Tick(GaugeClock.DeltaTime);
            GaugeHudVisibilityTransitions.Tick(GaugeClock.DeltaTime);

            scnEditor editor = scnEditor.instance;
            if (editor != observedEditor)
            {
                // 장면 전환으로 에디터가 교체되면 이전 UI 참조 폐기
                observedEditor = editor;
                EditorGaugeButton.Destroy();

                if (editor != null)
                {
                    debugHud.ResetVisibility();
                    Main.BeginEditorSession();
                }
            }

            if (editor != null)
            {
                EditorGaugeButton.Ensure(editor);
                EditorGaugeButton.Sync();
            }
            else
            {
                EditorGaugeButton.Destroy();
                Main.SetSightreadGameplayLock(false);
            }

            bool modifiersHeld = !Main.Settings.IsCapturingShortcut
                && AreCommonKeysHeld();
            bool debugShortcutIsHeld = modifiersHeld && GetDebugKey(Main.Settings.DebugKey2);
            if (debugShortcutIsHeld && !debugShortcutWasHeld)
            {
                debugHud.Toggle();
            }
            debugShortcutWasHeld = debugShortcutIsHeld;

            bool canToggleMode = !Main.IsSightreadSelectionLocked;
            CheckSightreadShortcut(0, Main.Settings.SightreadKey3, modifiersHeld, canToggleMode);
            CheckSightreadShortcut(1, Main.Settings.SightreadKey4, modifiersHeld, canToggleMode);
            CheckSightreadShortcut(2, Main.Settings.SightreadKey5, modifiersHeld, canToggleMode);
            bool xShortcutIsHeld = modifiersHeld && GetDebugKey(Main.Settings.XPlanetGaugeKey);
            if (xShortcutIsHeld && !xShortcutWasHeld && canToggleMode)
                Main.ToggleXPlanetGaugeMode();
            xShortcutWasHeld = xShortcutIsHeld;

            bool noFailShortcutIsHeld = modifiersHeld && GetDebugKey(Main.Settings.NoFailDisableKey);
            if (noFailShortcutIsHeld && !noFailShortcutWasHeld && canToggleMode)
                Main.ToggleNoFailDisableMode();
            noFailShortcutWasHeld = noFailShortcutIsHeld;

            debugHud.Update();
        }

        internal static bool AreCommonKeysHeld()
        {
            return GetDebugKey(Main.Settings.SightreadKey1)
                && GetDebugKey(Main.Settings.SightreadKey2);
        }

        private static bool GetDebugKey(KeyCode key)
        {
            // 기존 "Shift" 단축키는 좌우 모두 인식
            return key == KeyCode.LeftShift
                ? Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
                : Input.GetKey(key);
        }

        private void CheckSightreadShortcut(int index, KeyCode key, bool modifiersHeld, bool canToggle)
        {
            bool held = modifiersHeld && GetDebugKey(key);
            if (held && !sightreadShortcutWasHeld[index] && canToggle)
                Main.ToggleSightreadMode(index + 1);
            sightreadShortcutWasHeld[index] = held;
        }

        private void LateUpdate()
        {
            // 게임 HUD 배치가 끝난 뒤 게이지 위치 계산
            if (mainGaugeHud != null)
            {
                mainGaugeHud.Update();
            }
        }

        private void OnDestroy()
        {
            EditorGaugeButton.Destroy();

            if (mainGaugeHud != null)
            {
                mainGaugeHud.Dispose();
                mainGaugeHud = null;
            }

            if (debugHud != null)
            {
                debugHud.Dispose();
                debugHud = null;
            }

            if (instance == this)
            {
                instance = null;
            }
        }
    }
}
