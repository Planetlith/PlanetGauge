using System;
using UnityEngine;

namespace PlanetGauge
{
    /// HUD 애니메이션 전용 시계 / 녹화 중엔 녹화기 시간 사용
    /// 게이지 값·판정에는 사용하지 않음
    internal static class GaugeClock
    {
        private static Func<double> external;
        private static double externalLast;
        private static bool externalPrimed;
        private static int advancedFrame = -1;
        private static float delta;
        private static double time;

        internal static float DeltaTime
        {
            get
            {
                Advance();
                return delta;
            }
        }

        internal static float Time
        {
            get
            {
                Advance();
                return (float)time;
            }
        }

        internal static bool IsExternal
        {
            get { return external != null; }
        }

        internal static void SetExternal(Func<double> source)
        {
            external = source;
            externalPrimed = false;
        }

        internal static void ClearExternal()
        {
            external = null;
            externalPrimed = false;
        }

        private static void Advance()
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame == advancedFrame)
            {
                return;
            }

            advancedFrame = frame;
            double step = external != null
                ? ReadExternalStep()
                : UnityEngine.Time.unscaledDeltaTime;
            if (double.IsNaN(step) || double.IsInfinity(step) || step < 0d)
            {
                step = 0d;
            }

            delta = (float)step;
            time += step;
        }

        private static double ReadExternalStep()
        {
            double now;
            try
            {
                now = external();
            }
            catch (Exception exception)
            {
                // 녹화기 시계 오류 시 실제 시간으로 복귀 / 로그는 한 번만
                external = null;
                externalPrimed = false;
                Main.LogException("외부 HUD 시계를 읽지 못해 실제 시간으로 돌아갑니다.", exception);
                return UnityEngine.Time.unscaledDeltaTime;
            }

            if (double.IsNaN(now) || double.IsInfinity(now))
            {
                return 0d;
            }

            // 교체 직후 시간이 튀지 않도록 첫 프레임은 기준점만 설정
            double step = externalPrimed ? now - externalLast : 0d;
            externalLast = now;
            externalPrimed = true;
            return step;
        }
    }
}
