using System;
using UnityEngine;

namespace PlanetGauge
{
    /// <summary>
    /// HUD 애니메이션 전용 단조 시계다. 평소에는 Time.unscaledDeltaTime을 누적하고,
    /// 외부 녹화기가 시계를 공급하면 그 시간의 차분을 누적한다.
    /// 같은 Unity 프레임에서는 여러 번 읽어도 한 번만 진행하므로 시계 교체 순간에도 끊기지 않는다.
    /// 게이지 값·판정은 이 시계를 쓰지 않는다.
    /// </summary>
    internal static class GaugeClock
    {
        private static Func<double> external;
        private static double externalLast;
        private static bool externalPrimed;
        private static int advancedFrame = -1;
        private static float delta;
        private static double time;

        /// <summary>이번 프레임의 HUD 경과 시간(초).</summary>
        internal static float DeltaTime
        {
            get
            {
                Advance();
                return delta;
            }
        }

        /// <summary>HUD 애니메이션 기준 시각(초). 단조 증가한다.</summary>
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
                // 녹화기 시계가 깨지면 실제 시간으로 돌아가고 한 번만 기록한다.
                external = null;
                externalPrimed = false;
                Main.LogException("외부 HUD 시계를 읽지 못해 실제 시간으로 돌아갑니다.", exception);
                return UnityEngine.Time.unscaledDeltaTime;
            }

            if (double.IsNaN(now) || double.IsInfinity(now))
            {
                return 0d;
            }

            // 첫 프레임은 기준점만 잡는다. 교체 직후 시각이 크게 튀지 않게 한다.
            double step = externalPrimed ? now - externalLast : 0d;
            externalLast = now;
            externalPrimed = true;
            return step;
        }
    }
}
