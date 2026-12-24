namespace PlanetGauge
{
    /// 설정창에서 고르는 중인 스킨 값 / 스킨 적용을 눌러야 설정에 저장
    internal sealed class GaugeSkinSelection
    {
        internal string HealthPath;
        internal string FramePath;
        internal GaugeSkinFillDirection Direction;
        internal float FrameOffsetX;
        internal float FrameOffsetY;

        internal static GaugeSkinSelection From(PlanetGaugeSettings settings)
        {
            return new GaugeSkinSelection
            {
                HealthPath = settings.HealthSkinImagePath,
                FramePath = settings.FrameSkinImagePath,
                Direction = settings.SkinFillDirection,
                FrameOffsetX = settings.FrameSkinOffsetX,
                FrameOffsetY = settings.FrameSkinOffsetY
            };
        }

        internal void CopyTo(PlanetGaugeSettings settings)
        {
            settings.HealthSkinImagePath = HealthPath;
            settings.FrameSkinImagePath = FramePath;
            settings.SkinFillDirection = Direction;
            settings.FrameSkinOffsetX = FrameOffsetX;
            settings.FrameSkinOffsetY = FrameOffsetY;
        }
    }
}
