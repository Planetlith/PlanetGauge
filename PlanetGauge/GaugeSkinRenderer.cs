using System;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetGauge
{
    internal sealed class GaugeSkinLayerGraphic : MaskableGraphic
    {
        private Texture layerTexture;
        private Rect localRect;
        private Rect uvRect;

        public override Texture mainTexture
        {
            get { return layerTexture == null ? s_WhiteTexture : layerTexture; }
        }

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        internal void SetLayer(Texture texture, Rect destination, Rect uv, Color tint)
        {
            if (layerTexture == texture
                && RectApproximately(localRect, destination)
                && RectApproximately(uvRect, uv)
                && color.Equals(tint))
            {
                return;
            }

            layerTexture = texture;
            localRect = destination;
            uvRect = uv;
            color = tint;
            SetMaterialDirty();
            SetVerticesDirty();
        }

        internal void ClearLayer()
        {
            SetLayer(null, default(Rect), default(Rect), Color.clear);
        }

        protected override void OnPopulateMesh(VertexHelper vertexHelper)
        {
            vertexHelper.Clear();
            if (layerTexture == null
                || color.a <= 0f
                || localRect.width <= 0f
                || localRect.height <= 0f
                || uvRect.width <= 0f
                || uvRect.height <= 0f)
            {
                return;
            }

            Color32 vertexColor = color;
            vertexHelper.AddVert(
                new Vector2(localRect.xMin, localRect.yMin),
                vertexColor,
                new Vector2(uvRect.xMin, uvRect.yMin));
            vertexHelper.AddVert(
                new Vector2(localRect.xMin, localRect.yMax),
                vertexColor,
                new Vector2(uvRect.xMin, uvRect.yMax));
            vertexHelper.AddVert(
                new Vector2(localRect.xMax, localRect.yMax),
                vertexColor,
                new Vector2(uvRect.xMax, uvRect.yMax));
            vertexHelper.AddVert(
                new Vector2(localRect.xMax, localRect.yMin),
                vertexColor,
                new Vector2(uvRect.xMax, uvRect.yMin));
            vertexHelper.AddTriangle(0, 1, 2);
            vertexHelper.AddTriangle(2, 3, 0);
        }

        private static bool RectApproximately(Rect left, Rect right)
        {
            return Mathf.Approximately(left.x, right.x)
                && Mathf.Approximately(left.y, right.y)
                && Mathf.Approximately(left.width, right.width)
                && Mathf.Approximately(left.height, right.height);
        }
    }

    internal sealed class GaugeSkinRenderer : IDisposable
    {
        private static readonly Rect FullUv = new Rect(0f, 0f, 1f, 1f);

        private readonly GameObject layerRootObject;
        private readonly GaugeSkinCompositor compositor;
        // 뒤에서 앞으로: 프레임 / 체력 / Blindfold
        private readonly GaugeSkinLayer[] layers = new GaugeSkinLayer[3];
        private readonly GaugeSkinLayerGraphic[] layerGraphics;
        private readonly GaugeSkinLayerGraphic compositeGraphic;

        internal GaugeSkinRenderer(Transform parent)
        {
            layerRootObject = new GameObject(
                "PlanetGauge.SkinLayers",
                typeof(RectTransform));
            layerRootObject.transform.SetParent(parent, false);
            Stretch(layerRootObject.GetComponent<RectTransform>());

            // 형제 순서가 곧 그리는 순서
            layerGraphics = new[]
            {
                CreateLayerGraphic("PlanetGauge.SkinFrame", layerRootObject.transform),
                CreateLayerGraphic("PlanetGauge.SkinHealth", layerRootObject.transform),
                CreateLayerGraphic("PlanetGauge.SkinBlindfold", layerRootObject.transform)
            };
            compositeGraphic = CreateLayerGraphic(
                "PlanetGauge.SkinComposite",
                layerRootObject.transform);
            compositor = new GaugeSkinCompositor();
            if (compositor.DisplayMaterial != null)
            {
                compositeGraphic.material = compositor.DisplayMaterial;
            }

            SetActive(false);
        }

        public void Dispose()
        {
            compositor.Dispose();
        }

        internal void Update(
            RectTransform rootRect,
            float progress,
            float blindfoldOpacity,
            float barAlpha,
            GaugePixelGrid pixelGrid)
        {
            GaugeSkinAsset skin = GaugeSkinManager.Current;
            if (skin == null || rootRect == null)
            {
                ClearLayers();
                SetActive(false);
                return;
            }

            float animationTime = GaugeClock.Time;
            skin.Health.UpdateAnimation(animationTime);
            if (skin.Frame != null)
            {
                skin.Frame.UpdateAnimation(animationTime);
            }

            SetActive(true);
            FillLayers(skin, rootRect, progress, blindfoldOpacity);
            DrawLayers(Mathf.Clamp01(barAlpha), pixelGrid);
        }

        private void FillLayers(
            GaugeSkinAsset skin,
            RectTransform rootRect,
            float progress,
            float blindfoldOpacity)
        {
            float contentWidth = Mathf.Max(0.0001f, skin.ContentRect.Width);
            float pixelsToLocal = rootRect.rect.width / contentWidth;
            float clampedProgress = Mathf.Clamp01(progress);

            GaugeSkinRect visibleHealth = skin.HealthRect;
            Rect healthUv = GetUvRect(skin.Health);
            if (skin.Direction == GaugeSkinFillDirection.Vertical)
            {
                visibleHealth = new GaugeSkinRect(
                    visibleHealth.Left,
                    visibleHealth.Bottom,
                    visibleHealth.Right,
                    Mathf.Lerp(visibleHealth.Bottom, visibleHealth.Top, clampedProgress));
                healthUv.height *= clampedProgress;
            }
            else
            {
                visibleHealth = new GaugeSkinRect(
                    visibleHealth.Left,
                    visibleHealth.Bottom,
                    Mathf.Lerp(visibleHealth.Left, visibleHealth.Right, clampedProgress),
                    visibleHealth.Top);
                healthUv.width *= clampedProgress;
            }

            PlanetGaugeSettings settings = Main.Settings;
            Vector2 frameOffset = settings == null
                ? Vector2.zero
                : new Vector2(
                    settings.FrameSkinOffsetX,
                    settings.FrameSkinOffsetY);
            layers[0] = skin.Frame == null
                ? default(GaugeSkinLayer)
                : new GaugeSkinLayer
                {
                    Texture = skin.Frame.Texture,
                    Destination = ToLocalRect(
                        skin.FrameRect.Offset(frameOffset),
                        skin.ContentRect,
                        pixelsToLocal),
                    Uv = GetUvRect(skin.Frame),
                    Tint = Color.white
                };

            float clampedBlindfoldOpacity = Mathf.Clamp01(blindfoldOpacity);
            // 반투명 PNG에 현재 체력 경계가 비치지 않게 실제 채움 레이어 제거
            layers[1] = clampedBlindfoldOpacity >= 0.999f
                ? default(GaugeSkinLayer)
                : new GaugeSkinLayer
                {
                    Texture = skin.Health.Texture,
                    Destination = ToLocalRect(visibleHealth, skin.ContentRect, pixelsToLocal),
                    Uv = healthUv,
                    Tint = Color.white
                };
            layers[2] = new GaugeSkinLayer
            {
                Texture = skin.Health.Texture,
                Destination = ToLocalRect(skin.HealthRect, skin.ContentRect, pixelsToLocal),
                Uv = GetUvRect(skin.Health),
                Tint = new Color(0f, 0f, 0f, clampedBlindfoldOpacity)
            };
        }

        private void DrawLayers(float alpha, GaugePixelGrid pixelGrid)
        {
            int visibleCount = 0;
            for (int i = 0; i < layers.Length; i++)
            {
                visibleCount += layers[i].IsVisible ? 1 : 0;
            }

            // 겹친 채로 반투명할 때만 합성 / 불투명하면 결과가 같아 그대로 그림
            Texture composite;
            Rect destination;
            if (alpha > 0f
                && alpha < 0.999f
                && visibleCount > 1
                && compositor.TryCompose(layers, pixelGrid, out composite, out destination))
            {
                for (int i = 0; i < layerGraphics.Length; i++)
                {
                    layerGraphics[i].ClearLayer();
                }

                compositeGraphic.SetLayer(
                    composite,
                    destination,
                    FullUv,
                    GaugeSkinCompositor.GetDisplayTint(alpha));
                return;
            }

            compositeGraphic.ClearLayer();
            compositor.Release();
            for (int i = 0; i < layers.Length; i++)
            {
                if (!layers[i].IsVisible)
                {
                    layerGraphics[i].ClearLayer();
                    continue;
                }

                Color tint = layers[i].Tint;
                tint.a *= alpha;
                layerGraphics[i].SetLayer(
                    layers[i].Texture,
                    layers[i].Destination,
                    layers[i].Uv,
                    tint);
            }
        }

        private void ClearLayers()
        {
            for (int i = 0; i < layerGraphics.Length; i++)
            {
                // 파괴된 스킨 텍스처를 붙잡지 않게 비움
                layers[i] = default(GaugeSkinLayer);
                layerGraphics[i].ClearLayer();
            }

            compositeGraphic.ClearLayer();
            compositor.Release();
        }

        internal void SetVisible(bool visible)
        {
            if (layerRootObject.activeSelf != visible)
            {
                layerRootObject.SetActive(visible);
            }
        }

        private void SetActive(bool active)
        {
            SetVisible(active);
        }

        private static GaugeSkinLayerGraphic CreateLayerGraphic(
            string name,
            Transform parent)
        {
            GameObject layer = new GameObject(
                name,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(GaugeSkinLayerGraphic));
            layer.transform.SetParent(parent, false);
            RectTransform rect = layer.GetComponent<RectTransform>();
            Stretch(rect);
            GaugeSkinLayerGraphic graphic = layer.GetComponent<GaugeSkinLayerGraphic>();
            graphic.raycastTarget = false;
            return graphic;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }

        private static Rect GetUvRect(GaugeSkinTexture texture)
        {
            GaugeSkinPixelBounds bounds = texture.AlphaBounds;
            return new Rect(
                bounds.MinX / (float)texture.Width,
                bounds.MinY / (float)texture.Height,
                bounds.Width / (float)texture.Width,
                bounds.Height / (float)texture.Height);
        }

        private static Rect ToLocalRect(
            GaugeSkinRect source,
            GaugeSkinRect content,
            float scale)
        {
            Vector2 center = content.Center;
            return new Rect(
                (source.Left - center.x) * scale,
                (source.Bottom - center.y) * scale,
                source.Width * scale,
                source.Height * scale);
        }
    }
}
