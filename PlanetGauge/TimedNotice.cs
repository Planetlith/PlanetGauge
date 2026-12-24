using UnityEngine;

namespace PlanetGauge
{
    /// 설정창 알림 표시 시간 / 화면에 처음 보인 뒤 10초
    internal struct TimedNotice
    {
        private const float DisplaySeconds = 10f;

        private bool active;
        private bool shown;
        private int startFrame;
        private float expiresAt;

        internal static TimedNotice Start(bool temporary)
        {
            return new TimedNotice { active = temporary, startFrame = Time.frameCount };
        }

        internal bool IsExpired()
        {
            // 파일 창이 멈춘 시간이 섞이지 않게 다음 프레임부터 계산
            if (!active || startFrame == Time.frameCount)
            {
                return false;
            }

            if (!shown)
            {
                shown = true;
                expiresAt = Time.unscaledTime + DisplaySeconds;
            }

            return Time.unscaledTime >= expiresAt;
        }
    }
}
