using System;
using UnityEngine;

namespace PlanetGauge
{
    /// <summary>
    /// 외부 영상 녹화 모드(예: OrbitRender)를 위한 공개 캡처 API다.
    /// 녹화기는 PlanetGauge 어셈블리를 참조하지 않고 리플렉션으로 이 클래스만 찾는다.
    /// 멤버 이름·시그니처를 바꾸면 Version을 올린다.
    /// </summary>
    public static class CaptureApi
    {
        private static bool capturing;
        private static bool previousEditorGaugeEnabled;

        /// <summary>계약 버전. 하위 호환이 깨지는 변경에서만 올린다.</summary>
        public static int Version
        {
            get { return 1; }
        }

        /// <summary>모드가 켜져 있어 캡처를 시작할 수 있다.</summary>
        public static bool IsAvailable
        {
            get { return Main.IsEnabled; }
        }

        /// <summary>메인 HUD Canvas(PlanetGauge.MainHudCanvas). 아직 없으면 만든다. 비활성 상태면 null.</summary>
        public static Canvas HudCanvas
        {
            get
            {
                if (!Main.IsEnabled)
                {
                    return null;
                }

                try
                {
                    return RuntimeHost.MainHudCanvas;
                }
                catch (Exception exception)
                {
                    Main.LogException("캡처용 HUD Canvas를 준비하지 못했습니다.", exception);
                    return null;
                }
            }
        }

        /// <summary>
        /// 에디터 게이지를 켜고 HUD 애니메이션 시계를 <paramref name="seconds"/>로 바꾼다.
        /// 켜기 전 에디터 게이지 상태는 EndCapture에서 복원한다. 레벨 재생 전에 호출해야
        /// 게이지 세션이 정상적으로 준비된다.
        /// </summary>
        /// <param name="seconds">녹화 시간(초). 단조 증가해야 한다.</param>
        /// <returns>에디터 게이지가 켜졌으면 true.</returns>
        public static bool BeginCapture(Func<double> seconds)
        {
            if (seconds == null || !Main.IsEnabled)
            {
                return false;
            }

            try
            {
                if (!capturing)
                {
                    previousEditorGaugeEnabled = Main.EditorGaugeEnabled;
                }

                GaugeClock.SetExternal(seconds);
                capturing = true;
                Main.SetEditorGaugeEnabled(true);
                if (!Main.EditorGaugeEnabled)
                {
                    EndCapture();
                    return false;
                }

                if (Main.Logger != null)
                {
                    Main.Logger.Log("외부 녹화용 캡처를 시작했습니다.");
                }

                return true;
            }
            catch (Exception exception)
            {
                Main.LogException("외부 녹화용 캡처를 시작하지 못했습니다.", exception);
                EndCapture();
                return false;
            }
        }

        /// <summary>
        /// 시계를 실제 시간으로 되돌리고 에디터 게이지를 BeginCapture 전 상태로 복원한다.
        /// 캡처 중이 아니면 아무것도 하지 않는다.
        /// </summary>
        public static void EndCapture()
        {
            if (!capturing)
            {
                return;
            }

            capturing = false;
            GaugeClock.ClearExternal();
            try
            {
                if (Main.IsEnabled && Main.EditorGaugeEnabled != previousEditorGaugeEnabled)
                {
                    Main.SetEditorGaugeEnabled(previousEditorGaugeEnabled);
                }

                if (Main.Logger != null)
                {
                    Main.Logger.Log("외부 녹화용 캡처를 종료하고 에디터 게이지 상태를 복원했습니다.");
                }
            }
            catch (Exception exception)
            {
                Main.LogException("외부 녹화 종료 후 에디터 게이지 상태를 복원하지 못했습니다.", exception);
            }
        }

        /// <summary>모드 비활성화 시 캡처 상태만 정리한다(게이지는 Disable이 끈다).</summary>
        internal static void ResetForDisable()
        {
            capturing = false;
            GaugeClock.ClearExternal();
        }
    }
}
