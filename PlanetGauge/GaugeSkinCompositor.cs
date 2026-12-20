using System;
using UnityEngine;

namespace PlanetGauge
{
    internal struct GaugeSkinLayer
    {
        internal Texture Texture;
        internal Rect Destination;
        internal Rect Uv;
        internal Color Tint;

        internal bool IsVisible
        {
            get
            {
                return Texture != null
                    && Tint.a > 0f
                    && Destination.width > 0f
                    && Destination.height > 0f
                    && Uv.width > 0f
                    && Uv.height > 0f;
            }
        }
    }

    /// 게이지 로컬 좌표 → 출력 화면 픽셀 / Origin은 게이지 중심
    internal struct GaugePixelGrid
    {
        internal Vector2 Origin;
        internal Vector2 TargetSize;
        internal float Scale;

        internal bool IsValid
        {
            get { return Scale > 0f && TargetSize.x >= 1f && TargetSize.y >= 1f; }
        }
    }

    /// 스킨 레이어를 한 장으로 합침 / 투명도는 합친 결과에 한 번만 적용
    internal sealed class GaugeSkinCompositor : IDisposable
    {
        private const string DrawShaderName = "Sprites/Default";
        // RT는 알파가 이미 곱해진 색이라 UI/Default로 표시하면 반투명 부분이 어두워짐
        private static readonly string[] DisplayShaderNames =
        {
            "UI/Pause Planets",
            "Legacy Shaders/Particles/Alpha Blended Premultiply"
        };

        private const int EdgePadding = 1;
        private const int SizeStep = 32;

        private Material drawMaterial;
        private RenderTexture target;
        private bool available;

        internal GaugeSkinCompositor()
        {
            drawMaterial = CreateMaterial(DrawShaderName);
            for (int i = 0; i < DisplayShaderNames.Length && DisplayMaterial == null; i++)
            {
                DisplayMaterial = CreateMaterial(DisplayShaderNames[i]);
            }

            available = drawMaterial != null && DisplayMaterial != null;
            if (!available && Main.Logger != null)
            {
                Main.Logger.Warning("스킨 합성용 셰이더를 찾지 못해 레이어별 투명화로 표시합니다.");
            }
        }

        internal Material DisplayMaterial { get; private set; }

        internal bool TryCompose(
            GaugeSkinLayer[] layers,
            GaugePixelGrid grid,
            out Texture texture,
            out Rect destination)
        {
            texture = null;
            destination = default(Rect);
            RectInt region;
            if (!available || !TryGetRegion(layers, grid, out region))
            {
                return false;
            }

            try
            {
                EnsureTarget(region.width, region.height);
                Draw(layers, grid, region);
            }
            catch (Exception exception)
            {
                available = false;
                Release();
                Main.LogException("스킨 합성에 실패해 레이어별 투명화로 표시합니다.", exception);
                return false;
            }

            texture = target;
            destination = ToLocalRect(region, grid);
            return true;
        }

        /// 출력 픽셀 경계에 맞춘 영역 / 1:1로 표시돼 흐려지지 않음
        internal static bool TryGetRegion(
            GaugeSkinLayer[] layers,
            GaugePixelGrid grid,
            out RectInt region)
        {
            region = default(RectInt);
            if (!grid.IsValid)
            {
                return false;
            }

            bool found = false;
            float left = 0f;
            float bottom = 0f;
            float right = 0f;
            float top = 0f;
            for (int i = 0; i < layers.Length; i++)
            {
                if (!layers[i].IsVisible)
                {
                    continue;
                }

                Rect rect = layers[i].Destination;
                left = found ? Mathf.Min(left, rect.xMin) : rect.xMin;
                bottom = found ? Mathf.Min(bottom, rect.yMin) : rect.yMin;
                right = found ? Mathf.Max(right, rect.xMax) : rect.xMax;
                top = found ? Mathf.Max(top, rect.yMax) : rect.yMax;
                found = true;
            }

            if (!found)
            {
                return false;
            }

            // 화면 밖은 합성하지 않음
            int minimumX = ToPixel(Mathf.Floor(grid.Origin.x + left * grid.Scale) - EdgePadding, grid.TargetSize.x);
            int minimumY = ToPixel(Mathf.Floor(grid.Origin.y + bottom * grid.Scale) - EdgePadding, grid.TargetSize.y);
            int maximumX = ToPixel(Mathf.Ceil(grid.Origin.x + right * grid.Scale) + EdgePadding, grid.TargetSize.x);
            int maximumY = ToPixel(Mathf.Ceil(grid.Origin.y + top * grid.Scale) + EdgePadding, grid.TargetSize.y);
            if (maximumX <= minimumX || maximumY <= minimumY)
            {
                return false;
            }

            region = new RectInt(
                minimumX,
                minimumY,
                RoundUp(maximumX - minimumX),
                RoundUp(maximumY - minimumY));
            return true;
        }

        // 표시 셰이더가 정점 알파를 한 번 더 곱하므로 제곱근으로 넘김
        internal static Color GetDisplayTint(float opacity)
        {
            float root = Mathf.Sqrt(Mathf.Clamp01(opacity));
            return new Color(root, root, root, root);
        }

        internal static Rect ToLocalRect(RectInt region, GaugePixelGrid grid)
        {
            return new Rect(
                (region.x - grid.Origin.x) / grid.Scale,
                (region.y - grid.Origin.y) / grid.Scale,
                region.width / grid.Scale,
                region.height / grid.Scale);
        }

        internal void Release()
        {
            if (target == null)
            {
                return;
            }

            target.Release();
            UnityEngine.Object.Destroy(target);
            target = null;
        }

        public void Dispose()
        {
            available = false;
            Release();
            if (drawMaterial != null)
            {
                UnityEngine.Object.Destroy(drawMaterial);
                drawMaterial = null;
            }

            if (DisplayMaterial != null)
            {
                UnityEngine.Object.Destroy(DisplayMaterial);
                DisplayMaterial = null;
            }
        }

        private void EnsureTarget(int width, int height)
        {
            if (target != null && (target.width != width || target.height != height))
            {
                Release();
            }

            if (target == null)
            {
                target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                {
                    name = "PlanetGauge.SkinComposite",
                    antiAliasing = 1,
                    useMipMap = false,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.HideAndDontSave
                };
            }

            if (!target.IsCreated() && !target.Create())
            {
                throw new InvalidOperationException("RenderTexture.Create failed.");
            }
        }

        private void Draw(GaugeSkinLayer[] layers, GaugePixelGrid grid, RectInt region)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.PushMatrix();
            try
            {
                GL.Clear(false, true, Color.clear);
                GL.LoadPixelMatrix(0f, region.width, 0f, region.height);
                float offsetX = grid.Origin.x - region.x;
                float offsetY = grid.Origin.y - region.y;
                for (int i = 0; i < layers.Length; i++)
                {
                    if (layers[i].IsVisible)
                    {
                        DrawLayer(layers[i], grid.Scale, offsetX, offsetY);
                    }
                }
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
            }
        }

        private void DrawLayer(GaugeSkinLayer layer, float scale, float offsetX, float offsetY)
        {
            drawMaterial.mainTexture = layer.Texture;
            if (!drawMaterial.SetPass(0))
            {
                throw new InvalidOperationException("Material.SetPass failed.");
            }

            float left = layer.Destination.xMin * scale + offsetX;
            float right = layer.Destination.xMax * scale + offsetX;
            float bottom = layer.Destination.yMin * scale + offsetY;
            float top = layer.Destination.yMax * scale + offsetY;
            GL.Begin(GL.QUADS);
            GL.Color(layer.Tint);
            GL.TexCoord2(layer.Uv.xMin, layer.Uv.yMin);
            GL.Vertex3(left, bottom, 0f);
            GL.TexCoord2(layer.Uv.xMin, layer.Uv.yMax);
            GL.Vertex3(left, top, 0f);
            GL.TexCoord2(layer.Uv.xMax, layer.Uv.yMax);
            GL.Vertex3(right, top, 0f);
            GL.TexCoord2(layer.Uv.xMax, layer.Uv.yMin);
            GL.Vertex3(right, bottom, 0f);
            GL.End();
        }

        private static Material CreateMaterial(string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            return shader == null || !shader.isSupported
                ? null
                : new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private static int ToPixel(float value, float limit)
        {
            return (int)Mathf.Clamp(value, 0f, Mathf.Floor(limit));
        }

        // 1px 흔들림마다 RT를 다시 만들지 않게 크기를 묶음
        private static int RoundUp(int size)
        {
            return (size + SizeStep - 1) / SizeStep * SizeStep;
        }
    }
}
