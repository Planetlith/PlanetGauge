using System;
using UnityEngine;

namespace PlanetGauge
{
    /// OrbitRender 등 외부 녹화용 캡처 API
    /// 리플렉션으로 호출됨 / 이름·시그니처 변경 시 Version 올리기
    public static class CaptureApi
    {
        private static bool capturing;
        private static bool previousEditorGaugeEnabled;

        public static int Version
        {
            get { return 1; }
        }

        public static bool IsAvailable
        {
            get { return Main.IsEnabled; }
        }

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

        /// seconds: 녹화 시간(초), 단조 증가 / 레벨 재생 전에 호출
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

        internal static void ResetForDisable()
        {
            capturing = false;
            GaugeClock.ClearExternal();
        }
    }
}
