using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetGauge
{
    /// 에디터 게이지 토글 버튼 / 장면 전환 시 Destroy로 참조 해제
    internal static class EditorGaugeButton
    {
        private const float BarWidth = 72f;
        private const float BarHeight = 14f;
        private const float GapAboveShield = 8f;
        private const float LabelHeight = 22f;
        private const float LabelBottom = BarHeight * 0.5f + 3f;
        private const float LabelLineSpacing = 18f;
        private const float GuideLabelWidth = 120f;
        private const float GuideTeaseSeconds = 1.5f;

        private static readonly Color32 BorderColor = new Color32(8, 8, 8, 255);
        private static readonly Color32 DisabledColor = new Color32(184, 184, 184, 255);
        private static readonly Color32 DepletedColor = new Color32(58, 58, 58, 255);
        private static readonly Color32 StandardLowColor = new Color32(225, 51, 51, 255);
        private static readonly Color32 StandardMiddleColor = new Color32(248, 173, 0, 255);
        private static readonly Color32 StandardHighColor = new Color32(57, 146, 255, 255);
        private static readonly Color32 XPlanetGaugeLowColor = new Color32(122, 16, 16, 255);
        private static readonly Color32 XPlanetGaugeMiddleColor = new Color32(217, 43, 43, 255);
        private static readonly Color32 XPlanetGaugeHighColor = new Color32(255, 107, 107, 255);
        private static readonly Color32 SightreadColor = new Color32(69, 214, 107, 255);
        private static readonly Color32 NoFailDisableColor = new Color32(57, 146, 255, 255);
        private static readonly Color32 GuideColor = new Color32(255, 255, 255, 255);

        private static scnEditor owner;
        private static GameObject buttonObject;
        private static Button button;
        private static GaugeBarGraphic gaugeGraphic;
        private static RectTransform buttonRect; 
        private static RectTransform shieldRect;
        private static TextMeshProUGUI sightreadText;
        private static TextMeshProUGUI noFailText;
        private static bool guideTeased;
        private static float guideTeaseEndTime;
        private static readonly Vector3[] ShieldWorldCorners = new Vector3[4];

        internal static void Ensure(scnEditor editor)
        {
            if (editor == null || editor.buttonNoFail == null)
            {
                return;
            }

            if (owner == editor && buttonObject != null)
            {
                return;
            }

            Destroy();
            owner = editor;

            // 원본 버튼과 같은 부모를 써서 UI 스케일 공유
            Button shieldButton = editor.buttonNoFail;
            Transform parent = shieldButton.transform.parent;
            buttonObject = new GameObject(
                "Button_PlanetGaugeBar",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(GaugeBarGraphic),
                typeof(Button),
                typeof(LayoutElement));
            buttonObject.transform.SetParent(parent, false);
            buttonObject.transform.SetSiblingIndex(shieldButton.transform.GetSiblingIndex() + 1);

            buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.sizeDelta = new Vector2(BarWidth, BarHeight);
            buttonRect.localRotation = Quaternion.identity;
            buttonRect.localScale = Vector3.one;

            LayoutElement layoutElement = buttonObject.GetComponent<LayoutElement>();
            layoutElement.ignoreLayout = true;

            shieldRect = shieldButton.GetComponent<RectTransform>();
            button = buttonObject.GetComponent<Button>();
            button.onClick.AddListener(Toggle);
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            gaugeGraphic = buttonObject.GetComponent<GaugeBarGraphic>();
            button.targetGraphic = gaugeGraphic;
            noFailText = CreateLabel("NoFailDisableLabel", NoFailDisableColor);
            noFailText.text = "NF";
            sightreadText = CreateLabel("SightreadLabel", SightreadColor);
            Button labelButton = sightreadText.gameObject.AddComponent<Button>();
            labelButton.onClick.AddListener(OnGuideLabelClicked);
            labelButton.transition = Selectable.Transition.None;
            labelButton.navigation = navigation;
            Sync();
        }

        private static TextMeshProUGUI CreateLabel(string name, Color32 color)
        {
            GameObject labelObject = new GameObject(
                name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform rect = labelObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, LabelBottom);
            rect.sizeDelta = new Vector2(BarWidth, LabelHeight);
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.fontSize = 16f;
            label.fontStyle = FontStyles.Bold;
            label.color = color;
            label.richText = false;
            label.raycastTarget = false;
            GaugeHudFontManager.ApplyFont(label);
            return label;
        }

        internal static void Sync()
        {
            if (buttonObject == null
                || button == null
                || gaugeGraphic == null
                || owner == null)
            {
                return;
            }

            bool templateActive = owner.buttonNoFail != null
                && owner.buttonNoFail.gameObject.activeSelf;
            if (buttonObject.activeSelf != templateActive)
            {
                buttonObject.SetActive(templateActive);
            }

            if (owner.buttonNoFail != null)
            {
                button.interactable = owner.buttonNoFail.interactable;
                shieldRect = owner.buttonNoFail.GetComponent<RectTransform>();
                PositionAboveShield();
            }

            bool blindfolded = GaugeRuntime.IsBlindfolded;
            float blindfoldAlpha = GaugeVisualTransitions.BlindfoldAlpha;
            bool fullyBlindfolded = blindfolded && blindfoldAlpha >= 0.999f;
            float normalizedValue = fullyBlindfolded
                ? 1f
                : GaugeRuntime.MaximumGauge <= 0f
                ? 0f
                : (float)(GaugeRuntime.Current / GaugeRuntime.MaximumGauge);
            bool xPlanetGaugeActive = GaugeRuntime.IsXPlanetGaugeActive;
            gaugeGraphic.SetStyle(
                BorderColor,
                DisabledColor,
                DepletedColor,
                xPlanetGaugeActive ? XPlanetGaugeLowColor : StandardLowColor,
                xPlanetGaugeActive ? XPlanetGaugeMiddleColor : StandardMiddleColor,
                xPlanetGaugeActive ? XPlanetGaugeHighColor : StandardHighColor,
                2f);
            gaugeGraphic.SetBlindfoldOpacity(blindfoldAlpha);
            gaugeGraphic.SetState(Main.EditorGaugeEnabled, normalizedValue);
            SyncLabel();
        }

        private static void SyncLabel()
        {
            if (sightreadText == null || noFailText == null)
            {
                return;
            }

            bool noFailDisabled = Main.Settings != null && Main.Settings.NoFailDisableMode;
            GaugeHudFontManager.ApplyFont(noFailText);
            noFailText.enabled = noFailDisabled;
            // NF가 켜지면 SR은 한 줄 위로
            sightreadText.rectTransform.anchoredPosition =
                new Vector2(0f, LabelBottom + (noFailDisabled ? LabelLineSpacing : 0f));

            int mode = Main.SightreadMode;
            bool showGuide = mode == 0
                && Main.Settings != null
                && Main.Settings.IsEditorGuidePending;
            GaugeHudFontManager.ApplyFont(sightreadText);
            sightreadText.enabled = mode != 0 || showGuide;
            // 안내 중에만 글자 클릭 허용
            sightreadText.raycastTarget = showGuide;
            if (!sightreadText.enabled)
            {
                return;
            }

            string label = !showGuide
                ? "SR-" + mode
                : IsGuideTeasing
                    ? LocalizedStrings.EditorGuideNotHere
                    : LocalizedStrings.EditorGuideClickMe;
            if (sightreadText.text != label)
            {
                sightreadText.text = label;
                sightreadText.color = showGuide ? GuideColor : SightreadColor;
                sightreadText.rectTransform.sizeDelta =
                    new Vector2(showGuide ? GuideLabelWidth : BarWidth, LabelHeight);
            }
        }

        internal static void Destroy()
        {
            // Object.Destroy는 프레임 끝에 처리되므로 참조는 즉시 비우기
            if (buttonObject != null)
            {
                Object.Destroy(buttonObject);
            }

            owner = null;
            buttonObject = null;
            button = null;
            gaugeGraphic = null;
            buttonRect = null;
            shieldRect = null;
            sightreadText = null;
            noFailText = null;
            guideTeased = false;
        }

        private static bool IsGuideTeasing
        {
            get { return guideTeased && Time.unscaledTime < guideTeaseEndTime; }
        }

        /// 이스터에그 / 첫 글자 클릭은 1.5초간 장난, 이후엔 바 클릭과 동일
        private static void OnGuideLabelClicked()
        {
            // 선택된 채로 남아 스페이스·엔터에 다시 눌리는 것 방지
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            if (button == null || !button.interactable
                || sightreadText == null || !sightreadText.raycastTarget
                || IsGuideTeasing)
            {
                return;
            }

            if (guideTeased)
            {
                Toggle();
                return;
            }

            guideTeased = true;
            guideTeaseEndTime = Time.unscaledTime + GuideTeaseSeconds;
            SyncLabel();
        }

        private static void Toggle()
        {
            bool enabled = !Main.EditorGaugeEnabled;
            Main.SetEditorGaugeEnabled(enabled);
            Main.CompleteEditorGuide();
            Sync();

            if (owner != null)
            {
                owner.ShowNotification(enabled
                    ? LocalizedStrings.GaugeEnabled
                    : LocalizedStrings.GaugeDisabled);
            }
        }

        private static void PositionAboveShield()
        {
            if (buttonRect == null || shieldRect == null || shieldRect.parent == null)
            {
                return;
            }

            // 레이아웃·해상도·방패 애니메이션을 따라가도록 매 프레임 읽기
            shieldRect.GetWorldCorners(ShieldWorldCorners);
            Vector3 shieldTopCenterWorld = (ShieldWorldCorners[1] + ShieldWorldCorners[2]) * 0.5f;
            Vector3 shieldTopCenterLocal =
                shieldRect.parent.InverseTransformPoint(shieldTopCenterWorld);

            buttonRect.localPosition = shieldTopCenterLocal
                + new Vector3(0f, GapAboveShield + BarHeight * 0.5f, 0f);
            buttonRect.localRotation = Quaternion.identity;
            buttonRect.localScale = Vector3.one;
        }
    }
}
