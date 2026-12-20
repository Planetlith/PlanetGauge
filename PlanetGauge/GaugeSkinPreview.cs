using System;
using System.IO;
using UnityEngine;

namespace PlanetGauge
{
    /// 설정창 스킨 탭의 샘플 미리보기와 위치 가이드 이미지
    internal static class GaugeSkinPreview
    {
        // 안내 이미지(600x180)와 같은 비율
        private const int SampleWidth = 380;
        private const int SampleHeight = 114;
        private const int GuideWidth = 160;
        private const int GuideHeight = 48;

        private static readonly SkinSlot health = new SkinSlot();
        private static readonly SkinSlot frame = new SkinSlot();
        private static readonly BundledImage sample =
            new BundledImage("SkinSample.png", SampleWidth, SampleHeight);
        private static readonly BundledImage healthGuide =
            new BundledImage("SkinGuideHealth.png", GuideWidth, GuideHeight);
        private static readonly BundledImage frameGuide =
            new BundledImage("SkinGuideFrame.png", GuideWidth, GuideHeight);

        internal static void DrawHealthGuide()
        {
            healthGuide.Draw();
        }

        internal static void DrawFrameGuide()
        {
            frameGuide.Draw();
        }

        internal static void DrawSample(PlanetGaugeSettings settings)
        {
            health.Load(settings.HealthSkinImagePath, LocalizedStrings.HealthImageAsset);
            frame.Load(settings.FrameSkinImagePath, LocalizedStrings.FrameImageAsset);
            if (health.IsEmpty && frame.IsEmpty)
            {
                sample.Draw();
                return;
            }

            DrawSkin(
                ReserveRect(SampleWidth, SampleHeight),
                new Vector2(settings.FrameSkinOffsetX, settings.FrameSkinOffsetY));
            DrawError(health.Error);
            DrawError(frame.Error);
        }

        /// 같은 경로라도 파일 내용이 바뀌었을 수 있어 다음에 그릴 때 다시 읽음
        internal static void Reload()
        {
            health.Clear();
            frame.Clear();
        }

        internal static void Dispose()
        {
            Reload();
            sample.Dispose();
            healthGuide.Dispose();
            frameGuide.Dispose();
        }

        private static void DrawSkin(Rect area, Vector2 frameOffset)
        {
            if (health.Texture == null && frame.Texture == null)
            {
                return;
            }

            GaugeSkinRect frameRect = frame.SourceRect.Offset(frameOffset);
            GaugeSkinRect content = health.Texture == null
                ? frameRect
                : frame.Texture == null
                ? health.SourceRect
                : GaugeSkinRect.Union(health.SourceRect, frameRect);
            // 인게임과 같은 순서 / 틀이 뒤, 체력이 앞
            DrawLayer(frame.Texture, FitRect(frameRect, content, area));
            DrawLayer(health.Texture, FitRect(health.SourceRect, content, area));
        }

        /// 전체(content)가 area 안에 비율대로 들어갈 때 source의 GUI 좌표 / GUI는 위가 0
        internal static Rect FitRect(GaugeSkinRect source, GaugeSkinRect content, Rect area)
        {
            float scale = Mathf.Min(
                area.width / Mathf.Max(0.0001f, content.Width),
                area.height / Mathf.Max(0.0001f, content.Height));
            Vector2 center = content.Center;
            return new Rect(
                area.center.x + (source.Left - center.x) * scale,
                area.center.y - (source.Top - center.y) * scale,
                source.Width * scale,
                source.Height * scale);
        }

        private static void DrawLayer(Texture2D texture, Rect destination)
        {
            if (texture != null)
            {
                GUI.DrawTexture(destination, texture, ScaleMode.StretchToFill, true);
            }
        }

        private static void DrawError(string error)
        {
            if (!string.IsNullOrEmpty(error))
            {
                GUILayout.Label(error);
            }
        }

        private static Rect ReserveRect(float width, float height)
        {
            return GUILayoutUtility.GetRect(
                width,
                height,
                GUILayout.Width(width),
                GUILayout.Height(height));
        }

        private static Texture2D CreateThumbnail(
            GaugeSkinStill image,
            GaugeSkinPixelBounds crop,
            int maxWidth,
            int maxHeight)
        {
            float scale = Mathf.Min(1f, Mathf.Min(
                maxWidth / (float)crop.Width,
                maxHeight / (float)crop.Height));
            int width = Mathf.Max(1, Mathf.RoundToInt(crop.Width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(crop.Height * scale));

            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "PlanetGauge.SkinPreview";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(Shrink(image.Pixels, image.Width, crop, width, height));
            texture.Apply(false, true);
            return texture;
        }

        /// 알파 가중 면적 평균 축소 / 투명 픽셀의 색이 가장자리에 번지지 않음
        internal static Color32[] Shrink(
            Color32[] source,
            int sourceWidth,
            GaugeSkinPixelBounds crop,
            int width,
            int height)
        {
            Color32[] result = new Color32[width * height];
            float stepX = crop.Width / (float)width;
            float stepY = crop.Height / (float)height;
            for (int y = 0; y < height; y++)
            {
                float top = y * stepY;
                float bottom = Mathf.Min(crop.Height, top + stepY);
                for (int x = 0; x < width; x++)
                {
                    float left = x * stepX;
                    float right = Mathf.Min(crop.Width, left + stepX);
                    float red = 0f;
                    float green = 0f;
                    float blue = 0f;
                    float alpha = 0f;
                    float area = 0f;
                    for (int sourceY = (int)top; sourceY < bottom; sourceY++)
                    {
                        float coverY = Math.Min(sourceY + 1, bottom) - Math.Max(sourceY, top);
                        int row = (crop.MinY + sourceY) * sourceWidth + crop.MinX;
                        for (int sourceX = (int)left; sourceX < right; sourceX++)
                        {
                            float cover = coverY
                                * (Math.Min(sourceX + 1, right) - Math.Max(sourceX, left));
                            Color32 pixel = source[row + sourceX];
                            float weight = pixel.a * cover;
                            red += pixel.r * weight;
                            green += pixel.g * weight;
                            blue += pixel.b * weight;
                            alpha += weight;
                            area += cover;
                        }
                    }

                    if (alpha > 0f)
                    {
                        result[y * width + x] = new Color32(
                            ToByte(red / alpha),
                            ToByte(green / alpha),
                            ToByte(blue / alpha),
                            ToByte(alpha / area));
                    }
                }
            }

            return result;
        }

        private static byte ToByte(float value)
        {
            return (byte)Math.Min(255f, value + 0.5f);
        }

        /// 사용자가 고른 이미지 한 장 / 경로가 바뀔 때만 다시 읽음
        private sealed class SkinSlot
        {
            private string loadedPath;

            internal Texture2D Texture { get; private set; }
            internal GaugeSkinRect SourceRect { get; private set; }
            internal string Error { get; private set; }
            internal bool IsEmpty { get { return loadedPath == null; } }

            internal void Load(string path, string label)
            {
                if (string.IsNullOrWhiteSpace(path))
                {
                    Clear();
                    return;
                }
                if (string.Equals(path, loadedPath, StringComparison.Ordinal))
                {
                    return;
                }

                Clear();
                loadedPath = path;
                try
                {
                    GaugeSkinStill image = GaugeSkinManager.LoadStill(path, label);
                    SourceRect = image.Bounds.GetCenteredRect(image.Width, image.Height);
                    Texture = CreateThumbnail(image, image.Bounds, SampleWidth, SampleHeight);
                }
                catch (Exception exception)
                {
                    Error = exception.Message;
                }
            }

            internal void Clear()
            {
                DestroyTexture(Texture);
                Texture = null;
                SourceRect = default(GaugeSkinRect);
                Error = null;
                loadedPath = null;
            }
        }

        /// 모드에 들어 있는 안내 이미지 한 장
        private sealed class BundledImage
        {
            private readonly string fileName;
            private readonly int width;
            private readonly int height;
            private Texture2D texture;
            private bool loadAttempted;

            internal BundledImage(string fileName, int width, int height)
            {
                this.fileName = fileName;
                this.width = width;
                this.height = height;
            }

            internal void Draw()
            {
                if (!loadAttempted)
                {
                    loadAttempted = true;
                    Load();
                }

                DrawLayer(texture, ReserveRect(width, height));
            }

            internal void Dispose()
            {
                DestroyTexture(texture);
                texture = null;
                loadAttempted = false;
            }

            private void Load()
            {
                try
                {
                    GaugeSkinStill image = GaugeSkinManager.LoadStill(
                        Path.Combine(Main.ModDirectory, "Assets", fileName),
                        fileName);
                    texture = CreateThumbnail(
                        image,
                        new GaugeSkinPixelBounds(0, 0, image.Width - 1, image.Height - 1),
                        width,
                        height);
                }
                catch (Exception exception)
                {
                    Main.LogException("스킨 안내 이미지를 읽지 못했습니다: " + fileName, exception);
                }
            }
        }

        private static void DestroyTexture(Texture2D texture)
        {
            if (texture != null)
            {
                UnityEngine.Object.Destroy(texture);
            }
        }
    }
}
