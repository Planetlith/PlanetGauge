using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityModManagerNet;

namespace PlanetGauge
{
    /// UMM 설정 + GUI / public 필드명 = 저장 키, 변경 주의
    public sealed class PlanetGaugeSettings : UnityModManager.ModSettings
    {
        private const float FrameOffsetLimit = 4096f;
        private const float SkinImageColumnWidth = 390f;
        private const int CurrentHudTextDefaultsVersion = 2;
        private const int CurrentEditorGuideVersion = 1;
        private const float DefaultMainGaugeWidthPercent = 55f;
        private const float DefaultMainGaugeValueSizePercent = 120f;
        private const float DefaultAttributeTextSizePercent = 300f;
        private const float DefaultRateTokenSizePercent = 200f;
        private const float DefaultDeltaRateTokenSizePercent = 250f;
        private const float MinMainGaugeWidthPercent = 25f;
        private const float MaxMainGaugeWidthPercent = 150f;
        private const float MinAttributeTextSizePercent = 125f;
        private const float MaxAttributeTextSizePercent = 800f;

        private static readonly string[] LanguageLabels =
        {
            "한글",
            "ENG"
        };

        private static readonly string[] SightreadModeLabels = { "SR-1", "SR-2", "SR-3" };
        private static readonly KeyCode[] SightreadDefaultActionKeys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3
        };

        private string[] skinFillDirectionLabels;
        private int skinFillDirectionLabelsRevision = -1;
        private string[] fontModeLabels;
        private int fontModeLabelsRevision = -1;

        private GaugeSkinSelection skinSelection;
        private string frameOffsetXInput;
        private string frameOffsetYInput;
        private string mainGaugeOffsetXInput;
        private string mainGaugeOffsetYInput;
        private string valueTextOffsetXInput;
        private string valueTextOffsetYInput;
        private string attributeTextOffsetXInput;
        private string attributeTextOffsetYInput;
        private string rateTokenOffsetXInput;
        private string rateTokenOffsetYInput;
        private string deltaRateTokenOffsetXInput;
        private string deltaRateTokenOffsetYInput;
        private string customFontScaleInput;
        private enum ShortcutSlot
        {
            None,
            Common1,
            Common2,
            Sightread1,
            Sightread2,
            Sightread3,
            XPlanetGauge,
            NoFail,
            Debug
        }

        private ShortcutSlot captureSlot;
        private bool captureConflict;
        private int hudTextTarget;
        private string[] hudTextTargetLabels;
        private int hudTextTargetLabelsRevision = -1;
        private GUIStyle categoryHeadingStyle;
        private GUISkin categoryHeadingSkin;
        private GUIStyle boldLabelStyle;
        private GUISkin boldLabelSkin;
        private GUIStyle plainLabelStyle;
        private GUISkin plainLabelSkin;

        public float MainGaugeOffsetX;
        public float MainGaugeOffsetY = -158f;
        public float MainGaugeSizePercent = 100f;
        public float MainGaugeWidthPercent = DefaultMainGaugeWidthPercent;

        public float MainGaugeValueOffsetX;
        public float MainGaugeValueOffsetY = -14f;
        public float MainGaugeValueSizePercent = DefaultMainGaugeValueSizePercent;
        public bool MainGaugeShowDecimalValue = true;
        public bool MainGaugeValueAttachedToMainGauge = true;
        public float MainGaugeValueScreenOffsetX;
        public float MainGaugeValueScreenOffsetY;
        public bool AttributeTextAttachedToMainGauge = true;
        public float AttributeTextScreenOffsetX;
        public float AttributeTextScreenOffsetY;
        public float AttributeTextSizePercent = DefaultAttributeTextSizePercent;
        public bool RateTokenAttachedToMainGauge = true;
        public float RateTokenScreenOffsetX;
        public float RateTokenScreenOffsetY;
        public float RateTokenSizePercent = DefaultRateTokenSizePercent;
        public bool DeltaRateTokenAttachedToMainGauge = true;
        public float DeltaRateTokenScreenOffsetX;
        public float DeltaRateTokenScreenOffsetY;
        public float DeltaRateTokenSizePercent = DefaultDeltaRateTokenSizePercent;
        public bool AlwaysShowDeltaRateToken;
        public int HudTextDefaultsVersion;
        public int EditorGuideVersion;
        public KeyCode DebugKey1 = KeyCode.LeftShift; // 구 설정 파일 호환용 / 현재는 SightreadKey1·2 사용
        public KeyCode DebugKey2 = KeyCode.F3;
        public KeyCode SightreadKey1 = KeyCode.LeftShift;
        public KeyCode SightreadKey2 = KeyCode.P;
        public KeyCode SightreadKey3 = KeyCode.Alpha1;
        public KeyCode SightreadKey4 = KeyCode.Alpha2;
        public KeyCode SightreadKey5 = KeyCode.Alpha3;
        public KeyCode XPlanetGaugeKey = KeyCode.X;
        public KeyCode NoFailDisableKey = KeyCode.N;

        public int MainGaugeColorR = 255;
        public int MainGaugeColorG = 255;
        public int MainGaugeColorB = 255;
        public int MainGaugeValueColorR = 255;
        public int MainGaugeValueColorG = 255;
        public int MainGaugeValueColorB = 255;
        public bool MainGaugeValueColorIndependent;
        public bool DisableHudHideAnimation;
        public bool DisableResultsHudAnimation;
        public bool DisableResultsHudTransparency;
        public float CustomFontScalePercent = GaugeHudFontManager.DefaultCustomFontScalePercent;
        public PlanetGaugeFontMode FontMode = PlanetGaugeFontMode.Default;
        public bool CustomFontSettingsVisible;
        public string CustomFontFilePath = string.Empty;

        public bool CustomGaugeSkinEnabled;
        public bool MapSettingsTransferVisible;
        public bool CustomSkinSettingsVisible;
        public bool GaugePositionSettingsVisible;
        public bool AdvancedSettingsVisible;
        public bool ColorSettingsVisible;
        public string HealthSkinImagePath = string.Empty;
        public string FrameSkinImagePath = string.Empty;
        public GaugeSkinFillDirection SkinFillDirection = GaugeSkinFillDirection.Horizontal;
        public float FrameSkinOffsetX;
        public float FrameSkinOffsetY;
        public PlanetGaugeLanguage Language;
        public bool LanguageInitialized;
        public bool TranslateAttributeDisplayToKorean;
        public bool XPlanetGaugeMode;
        public bool NoFailDisableMode;
        public bool ShortcutSettingsVisible;
        internal bool IsCapturingShortcut { get { return captureSlot != ShortcutSlot.None; } }

        public override void Save(UnityModManager.ModEntry modEntry)
        {
            Save(this, modEntry);
        }

        // 실제 목적지는 GitHub Pages에서 변경 / 이 주소는 고정
        private const string WebsiteUrl = "https://planetlith.github.io/";
        private const string DiscordUrl = "https://planetlith.github.io/Discord/";
        private const string KoreanGuideUrl = "https://planetlith.github.io/Guide/ko/";
        private const string EnglishGuideUrl = "https://planetlith.github.io/Guide/en/";

        internal void DrawGui()
        {
            DrawLanguageSelector();
            GUILayout.Space(8f);
            DrawLinkButtons();
            GUILayout.Space(14f);

            DrawGaugeModeSection();
            GUILayout.Space(14f);

            DrawMapSettingsTransferSection();

            GUILayout.Space(10f);
            CustomSkinSettingsVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.CustomGaugeSkin, CustomSkinSettingsVisible);
            if (CustomSkinSettingsVisible)
                DrawCustomSkinSection();

            GUILayout.Space(10f);
            CustomFontSettingsVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.FontSettingsCategory, CustomFontSettingsVisible);
            if (CustomFontSettingsVisible)
                DrawFontSection();

            GUILayout.Space(10f);
            GaugePositionSettingsVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.GaugePositionCategory, GaugePositionSettingsVisible);
            if (GaugePositionSettingsVisible)
                DrawGaugePositionSection();

            GUILayout.Space(10f);
            ColorSettingsVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.ColorCategory, ColorSettingsVisible);
            if (ColorSettingsVisible)
                DrawColorSection();

            GUILayout.Space(10f);
            AdvancedSettingsVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.DisplayOptionsCategory, AdvancedSettingsVisible);
            if (AdvancedSettingsVisible)
                DrawDisplayOptionsSection();

            GUILayout.Space(10f);
            ShortcutSettingsVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.ShortcutsCategory, ShortcutSettingsVisible);
            if (ShortcutSettingsVisible)
                DrawShortcutsSection();
            else
                CancelShortcutCapture();

            Sanitize();
        }

        private void DrawGaugeModeSection()
        {
            DrawCategoryHeading(LocalizedStrings.PlanetGaugeSettingsCategory);
            GUILayout.Label(LocalizedStrings.ModeOverridesEventsNote);

            bool selectionLocked = Main.IsSightreadSelectionLocked;
            if (selectionLocked)
            {
                Color previousColor = GUI.contentColor;
                GUI.contentColor = new Color(1f, 0.72f, 0.2f, 1f);
                GUILayout.Label(LocalizedStrings.ModesLockedDuringPlay);
                GUI.contentColor = previousColor;
            }
            GUILayout.Space(6f);

            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = previousGuiEnabled && !selectionLocked;
            XPlanetGaugeMode = DrawModeToggle(
                XPlanetGaugeMode,
                LocalizedStrings.XPlanetGaugeMode,
                FormatShortcut(XPlanetGaugeKey));
            GUI.enabled = previousGuiEnabled;
            if (XPlanetGaugeMode)
                DrawModeDescription(LocalizedStrings.XPlanetGaugeModeRequirement);

            DrawNoFailDisableSettings();
            DrawSightreadSettings();
        }

        private void DrawNoFailDisableSettings()
        {
            GUILayout.Space(4f);
            bool selectionLocked = Main.IsSightreadSelectionLocked;
            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = previousGuiEnabled && !selectionLocked;
            bool requested = DrawModeToggle(
                NoFailDisableMode,
                LocalizedStrings.NoFailDisableMode,
                FormatShortcut(NoFailDisableKey));
            GUI.enabled = previousGuiEnabled;
            if (requested != NoFailDisableMode)
                Main.SetNoFailDisableMode(requested);

            if (NoFailDisableMode)
                DrawModeDescription(LocalizedStrings.NoFailDisableModeDescription);
        }

        private void DrawSightreadSettings()
        {
            GUILayout.Space(4f);
            bool selectionLocked = Main.IsSightreadSelectionLocked;
            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = previousGuiEnabled && !selectionLocked;
            bool enabled = Main.SightreadMode != 0;
            bool requestedEnabled = DrawModeToggle(
                enabled,
                LocalizedStrings.SightreadMode,
                FormatShortcut(SightreadKey3, SightreadKey4, SightreadKey5));
            if (!selectionLocked && requestedEnabled != enabled)
                Main.SetSightreadMode(requestedEnabled ? Main.LastSightreadMode : 0);

            if (Main.SightreadMode != 0)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Space(20f);
                int selected = GUILayout.Toolbar(Main.SightreadMode - 1, SightreadModeLabels,
                    GUILayout.Width(180f), GUILayout.Height(22f));
                GUILayout.EndHorizontal();
                if (!selectionLocked && selected + 1 != Main.SightreadMode)
                    Main.SetSightreadMode(selected + 1);
            }
            GUI.enabled = previousGuiEnabled;

            if (Main.SightreadMode != 0)
            {
                DrawModeDescription(Main.SightreadMode == 1
                    ? LocalizedStrings.SightreadMode1Description
                    : Main.SightreadMode == 2
                    ? LocalizedStrings.SightreadMode2Description
                    : LocalizedStrings.SightreadMode3Description);
            }
        }

        /// 모드 토글 옆에 단축키 조합을 흐리게 표시
        private static bool DrawModeToggle(bool value, string label, string shortcut)
        {
            GUILayout.BeginHorizontal();
            bool result = GUILayout.Toggle(value, label, GUILayout.ExpandWidth(false));
            GUILayout.Space(12f);
            Color previousColor = GUI.contentColor;
            GUI.contentColor = new Color(1f, 1f, 1f, 0.55f);
            GUILayout.Label(shortcut, GUILayout.ExpandWidth(false));
            GUI.contentColor = previousColor;
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            return result;
        }

        private static void DrawModeDescription(string text)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Space(20f);
            GUILayout.Label(text);
            GUILayout.EndHorizontal();
        }

        private void DrawCustomSkinSection()
        {
            GaugeSkinSelection skin = skinSelection
                ?? (skinSelection = GaugeSkinSelection.From(this));
            GUILayout.Label(LocalizedStrings.SampleImage, GetBoldLabelStyle());
            GaugeSkinPreview.DrawSample(skin);
            GUILayout.Space(6f);

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(SkinImageColumnWidth));
            GUILayout.Label(LocalizedStrings.Format(
                LocalizedStrings.HealthImage,
                GetDisplayFileName(skin.HealthPath)));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(LocalizedStrings.SelectImage, GUILayout.Width(180f)))
            {
                skin.HealthPath = GaugeSkinManager.PickImage(
                    skin.HealthPath,
                    LocalizedStrings.SelectHealthImageDialog);
                GaugeSkinPreview.Reload();
            }
            if (GUILayout.Button(LocalizedStrings.ClearImage, GUILayout.Width(160f)))
            {
                skin.HealthPath = string.Empty;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GaugeSkinPreview.DrawHealthGuide();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(SkinImageColumnWidth));
            GUILayout.Label(LocalizedStrings.Format(
                LocalizedStrings.FrameImageOptional,
                GetDisplayFileName(skin.FramePath)));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(LocalizedStrings.SelectImage, GUILayout.Width(180f)))
            {
                string selectedFramePath = GaugeSkinManager.PickImage(
                    skin.FramePath,
                    LocalizedStrings.SelectFrameImageDialog);
                if (!string.Equals(
                    skin.FramePath,
                    selectedFramePath,
                    StringComparison.OrdinalIgnoreCase))
                {
                    skin.FrameOffsetX = 0f;
                    skin.FrameOffsetY = 0f;
                    frameOffsetXInput = null;
                    frameOffsetYInput = null;
                }
                skin.FramePath = selectedFramePath;
                GaugeSkinPreview.Reload();
            }
            if (GUILayout.Button(LocalizedStrings.ClearImage, GUILayout.Width(160f)))
            {
                skin.FramePath = string.Empty;
                skin.FrameOffsetX = 0f;
                skin.FrameOffsetY = 0f;
                frameOffsetXInput = null;
                frameOffsetYInput = null;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
            GaugeSkinPreview.DrawFrameGuide();
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();

            GUILayout.Label(LocalizedStrings.FillDirection);
            RefreshSkinFillDirectionLabels();
            skin.Direction = (GaugeSkinFillDirection)GUILayout.SelectionGrid(
                (int)skin.Direction,
                skinFillDirectionLabels,
                2,
                GUILayout.Width(420f));
            GUILayout.Label(LocalizedStrings.FrameOffset);
            skin.FrameOffsetX = DrawFloatField(
                LocalizedStrings.FrameX,
                skin.FrameOffsetX,
                ref frameOffsetXInput,
                "PlanetGauge.FrameOffsetX");
            skin.FrameOffsetY = DrawFloatField(
                LocalizedStrings.FrameY,
                skin.FrameOffsetY,
                ref frameOffsetYInput,
                "PlanetGauge.FrameOffsetY");
            GUILayout.BeginHorizontal();
            GUILayout.Space(96f);
            if (GUILayout.Button(LocalizedStrings.ResetFrameOffset, GUILayout.Width(180f)))
            {
                skin.FrameOffsetX = 0f;
                skin.FrameOffsetY = 0f;
                frameOffsetXInput = null;
                frameOffsetYInput = null;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(LocalizedStrings.ApplyCustomSkin, GUILayout.Width(180f)))
            {
                GaugeSkinManager.TryApply(this, skin, true);
                GaugeSkinPreview.Reload();
            }
            if (GUILayout.Button(LocalizedStrings.UseDefaultSkin, GUILayout.Width(180f)))
            {
                GaugeSkinManager.ResetToDefault(this);
            }
            GUILayout.EndHorizontal();

            string skinMessage = GaugeSkinManager.LastMessage;
            if (!string.IsNullOrWhiteSpace(skinMessage))
            {
                GUILayout.Label(skinMessage);
            }
        }

        private void DrawFontSection()
        {
            GUILayout.Label(LocalizedStrings.Format(
                LocalizedStrings.CurrentFontFile,
                GetCurrentFontDisplayName()));

            RefreshFontModeLabels();
            PlanetGaugeFontMode nextFontMode = (PlanetGaugeFontMode)GUILayout.SelectionGrid(
                (int)FontMode,
                fontModeLabels,
                3,
                GUILayout.Width(360f));
            if (nextFontMode != FontMode)
            {
                FontMode = nextFontMode;
                GaugeHudFontManager.ApplyMode(this, true);
            }

            if (FontMode == PlanetGaugeFontMode.Custom)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(LocalizedStrings.SelectFontFile, GUILayout.Width(180f)))
                {
                    string selectedFontPath = GaugeHudFontManager.PickFont(
                        CustomFontFilePath,
                        LocalizedStrings.SelectFontFileDialog);
                    if (!string.IsNullOrWhiteSpace(selectedFontPath)
                        && (!string.Equals(
                            CustomFontFilePath,
                            selectedFontPath,
                            StringComparison.OrdinalIgnoreCase)
                            || !GaugeHudFontManager.IsCustomFontLoaded))
                    {
                        CustomFontFilePath = selectedFontPath;
                        GaugeHudFontManager.ApplyMode(this, true);
                    }
                }
                if (GUILayout.Button(LocalizedStrings.ClearFontFile, GUILayout.Width(160f)))
                {
                    CustomFontFilePath = string.Empty;
                    GaugeHudFontManager.ApplyMode(this, true);
                }
                GUILayout.EndHorizontal();

                CustomFontScalePercent = DrawCustomFontScaleSlider(
                    LocalizedStrings.CustomFontScale,
                    CustomFontScalePercent,
                    ref customFontScaleInput,
                    "PlanetGauge.CustomFontScale");
                GUILayout.BeginHorizontal();
                GUILayout.Space(96f);
                if (GUILayout.Button(LocalizedStrings.ResetCustomFontScale, GUILayout.Width(190f)))
                {
                    CustomFontScalePercent = GaugeHudFontManager.DefaultCustomFontScalePercent;
                    customFontScaleInput = null;
                }
                GUILayout.EndHorizontal();
            }

            if (!string.IsNullOrWhiteSpace(GaugeHudFontManager.LastMessage))
            {
                GUILayout.Label(GaugeHudFontManager.LastMessage);
            }
        }

        private void DrawGaugePositionSection()
        {
            GUILayout.Label(LocalizedStrings.MainGaugeSize);
            MainGaugeSizePercent = DrawFloatSlider(
                LocalizedStrings.Scale,
                MainGaugeSizePercent,
                25f,
                200f,
                "%");
            MainGaugeWidthPercent = DrawFloatSlider(
                LocalizedStrings.Width,
                MainGaugeWidthPercent,
                MinMainGaugeWidthPercent,
                MaxMainGaugeWidthPercent,
                "%");

            GUILayout.BeginHorizontal();
            GUILayout.Space(96f);
            if (GUILayout.Button(LocalizedStrings.ResetSize, GUILayout.Width(140f)))
            {
                MainGaugeSizePercent = 100f;
                MainGaugeWidthPercent = DefaultMainGaugeWidthPercent;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(14f);
            GUILayout.Space(10f);
            GUILayout.Label(LocalizedStrings.MainGaugePosition);
            MainGaugeOffsetX = DrawPositionSlider(
                "X",
                MainGaugeOffsetX,
                ref mainGaugeOffsetXInput,
                "PlanetGauge.MainGaugeOffsetX",
                -1000f,
                1000f);
            MainGaugeOffsetY = DrawPositionSlider(
                "Y",
                MainGaugeOffsetY,
                ref mainGaugeOffsetYInput,
                "PlanetGauge.MainGaugeOffsetY",
                -500f,
                1400f);

            GUILayout.BeginHorizontal();
            GUILayout.Space(96f);
            if (GUILayout.Button(LocalizedStrings.ResetPosition, GUILayout.Width(140f)))
            {
                MainGaugeOffsetX = 0f;
                MainGaugeOffsetY = -158f;
                mainGaugeOffsetXInput = null;
                mainGaugeOffsetYInput = null;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label(LocalizedStrings.HudTextCategory);
            RefreshHudTextTargetLabels();
            hudTextTarget = Mathf.Clamp(GUILayout.SelectionGrid(
                hudTextTarget,
                hudTextTargetLabels,
                hudTextTargetLabels.Length,
                GUILayout.Width(420f)), 0, hudTextTargetLabels.Length - 1);

            switch (hudTextTarget)
            {
                case 0:
                    if (DrawHudTextControls(
                        ref MainGaugeValueSizePercent, 50f, 200f,
                        ref MainGaugeValueAttachedToMainGauge,
                        ref MainGaugeValueScreenOffsetX, ref MainGaugeValueScreenOffsetY,
                        ref valueTextOffsetXInput, ref valueTextOffsetYInput,
                        "PlanetGauge.ValueTextOffset", 800f))
                    {
                        MainGaugeValueSizePercent = DefaultMainGaugeValueSizePercent;
                        MainGaugeValueOffsetX = 0f;
                        MainGaugeValueOffsetY = -14f;
                    }
                    break;
                case 1:
                    if (DrawHudTextControls(
                        ref AttributeTextSizePercent, MinAttributeTextSizePercent, MaxAttributeTextSizePercent,
                        ref AttributeTextAttachedToMainGauge,
                        ref AttributeTextScreenOffsetX, ref AttributeTextScreenOffsetY,
                        ref attributeTextOffsetXInput, ref attributeTextOffsetYInput,
                        "PlanetGauge.AttributeTextOffset", 1000f))
                    {
                        AttributeTextSizePercent = DefaultAttributeTextSizePercent;
                    }
                    break;
                case 2:
                    if (DrawHudTextControls(
                        ref RateTokenSizePercent, 25f, 500f,
                        ref RateTokenAttachedToMainGauge,
                        ref RateTokenScreenOffsetX, ref RateTokenScreenOffsetY,
                        ref rateTokenOffsetXInput, ref rateTokenOffsetYInput,
                        "PlanetGauge.RateTokenOffset", 1000f))
                    {
                        RateTokenSizePercent = DefaultRateTokenSizePercent;
                    }
                    break;
                default:
                    if (DrawHudTextControls(
                        ref DeltaRateTokenSizePercent, 25f, 500f,
                        ref DeltaRateTokenAttachedToMainGauge,
                        ref DeltaRateTokenScreenOffsetX, ref DeltaRateTokenScreenOffsetY,
                        ref deltaRateTokenOffsetXInput, ref deltaRateTokenOffsetYInput,
                        "PlanetGauge.DeltaRateTokenOffset", 1000f))
                    {
                        DeltaRateTokenSizePercent = DefaultDeltaRateTokenSizePercent;
                    }
                    break;
            }
        }

        /// HUD 텍스트 4종 공용 크기·위치 컨트롤 / 초기화를 누르면 true
        private static bool DrawHudTextControls(
            ref float sizePercent,
            float minimumSize,
            float maximumSize,
            ref bool attachedToGauge,
            ref float offsetX,
            ref float offsetY,
            ref string inputX,
            ref string inputY,
            string controlName,
            float range)
        {
            sizePercent = DrawFloatSlider(LocalizedStrings.TextSize, sizePercent, minimumSize, maximumSize, "%");
            bool independent = GUILayout.Toggle(!attachedToGauge, LocalizedStrings.IndependentPosition);
            attachedToGauge = !independent;
            if (independent)
            {
                offsetX = DrawPositionSlider("X", offsetX, ref inputX, controlName + "X", -range, range);
                offsetY = DrawPositionSlider("Y", offsetY, ref inputY, controlName + "Y", -range, range);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Space(96f);
            bool reset = GUILayout.Button(LocalizedStrings.ResetTextLayout, GUILayout.Width(190f));
            GUILayout.EndHorizontal();
            if (!reset)
                return false;

            attachedToGauge = true;
            offsetX = 0f;
            offsetY = 0f;
            inputX = null;
            inputY = null;
            return true;
        }

        private void DrawDisplayOptionsSection()
        {
            MainGaugeShowDecimalValue = GUILayout.Toggle(
                MainGaugeShowDecimalValue,
                LocalizedStrings.ShowDecimalHealth);
            MainGaugeValueColorIndependent = GUILayout.Toggle(
                MainGaugeValueColorIndependent,
                LocalizedStrings.IndependentGaugeValueColor);
            AlwaysShowDeltaRateToken = GUILayout.Toggle(
                AlwaysShowDeltaRateToken,
                LocalizedStrings.AlwaysShowDeltaRateToken);
            DisableHudHideAnimation = GUILayout.Toggle(
                DisableHudHideAnimation,
                LocalizedStrings.DisableHudHideAnimation);
            DisableResultsHudAnimation = GUILayout.Toggle(
                DisableResultsHudAnimation,
                LocalizedStrings.DisableResultsHudAnimation);
            DisableResultsHudTransparency = GUILayout.Toggle(
                DisableResultsHudTransparency,
                LocalizedStrings.DisableResultsHudTransparency);
            DrawResultsTransparencyWarning(DisableResultsHudTransparency);
        }

        private void RefreshHudTextTargetLabels()
        {
            if (hudTextTargetLabels != null && hudTextTargetLabelsRevision == LocalizedStrings.Revision)
                return;

            hudTextTargetLabels = new[]
            {
                LocalizedStrings.GaugeValueText,
                LocalizedStrings.AttributeText,
                LocalizedStrings.RateToken,
                LocalizedStrings.DeltaRateToken
            };
            hudTextTargetLabelsRevision = LocalizedStrings.Revision;
        }

        private void DrawColorSection()
        {
            GUILayout.Label(LocalizedStrings.MainGaugeColor);
            MainGaugeColorR = DrawColorSlider("R", MainGaugeColorR);
            MainGaugeColorG = DrawColorSlider("G", MainGaugeColorG);
            MainGaugeColorB = DrawColorSlider("B", MainGaugeColorB);

            GUILayout.BeginHorizontal();
            GUILayout.Space(96f);
            if (GUILayout.Button(LocalizedStrings.ResetColor, GUILayout.Width(180f)))
            {
                MainGaugeColorR = 255;
                MainGaugeColorG = 255;
                MainGaugeColorB = 255;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label(LocalizedStrings.GaugeValueColor);
            MainGaugeValueColorR = DrawColorSlider("R", MainGaugeValueColorR);
            MainGaugeValueColorG = DrawColorSlider("G", MainGaugeValueColorG);
            MainGaugeValueColorB = DrawColorSlider("B", MainGaugeValueColorB);

            GUILayout.BeginHorizontal();
            GUILayout.Space(96f);
            if (GUILayout.Button(LocalizedStrings.ResetGaugeValueColor, GUILayout.Width(220f)))
            {
                MainGaugeValueColorR = 255;
                MainGaugeValueColorG = 255;
                MainGaugeValueColorB = 255;
            }
            GUILayout.EndHorizontal();
        }

        internal void Sanitize()
        {
            MigrateHudTextDefaultsIfNeeded();

            // 직접 수정했거나 이전 버전에서 온 설정값 보정
            MainGaugeOffsetX = SanitizePositionFloat(MainGaugeOffsetX, 0f);
            MainGaugeOffsetY = SanitizePositionFloat(MainGaugeOffsetY, -158f);
            MainGaugeSizePercent = SanitizeFloat(MainGaugeSizePercent, 100f, 25f, 200f);
            MainGaugeWidthPercent = SanitizeFloat(
                MainGaugeWidthPercent,
                DefaultMainGaugeWidthPercent,
                MinMainGaugeWidthPercent,
                MaxMainGaugeWidthPercent);
            MainGaugeValueOffsetX = SanitizeFloat(MainGaugeValueOffsetX, 0f, -500f, 500f);
            MainGaugeValueOffsetY = SanitizeFloat(MainGaugeValueOffsetY, -14f, -300f, 300f);
            MainGaugeValueSizePercent = SanitizeFloat(
                MainGaugeValueSizePercent,
                DefaultMainGaugeValueSizePercent,
                50f,
                200f);
            MainGaugeValueScreenOffsetX = SanitizePositionFloat(MainGaugeValueScreenOffsetX, 0f);
            MainGaugeValueScreenOffsetY = SanitizePositionFloat(MainGaugeValueScreenOffsetY, 0f);
            AttributeTextScreenOffsetX = SanitizePositionFloat(AttributeTextScreenOffsetX, 0f);
            AttributeTextScreenOffsetY = SanitizePositionFloat(AttributeTextScreenOffsetY, 0f);
            AttributeTextSizePercent = SanitizeFloat(
                AttributeTextSizePercent,
                DefaultAttributeTextSizePercent,
                MinAttributeTextSizePercent,
                MaxAttributeTextSizePercent);
            RateTokenScreenOffsetX = SanitizePositionFloat(RateTokenScreenOffsetX, 0f);
            RateTokenScreenOffsetY = SanitizePositionFloat(RateTokenScreenOffsetY, 0f);
            RateTokenSizePercent = SanitizeFloat(
                RateTokenSizePercent,
                DefaultRateTokenSizePercent,
                25f,
                500f);
            DeltaRateTokenScreenOffsetX = SanitizePositionFloat(DeltaRateTokenScreenOffsetX, 0f);
            DeltaRateTokenScreenOffsetY = SanitizePositionFloat(DeltaRateTokenScreenOffsetY, 0f);
            DeltaRateTokenSizePercent = SanitizeFloat(
                DeltaRateTokenSizePercent,
                DefaultDeltaRateTokenSizePercent,
                25f,
                500f);
            CustomFontScalePercent = GaugeHudFontManager.SanitizeCustomFontScalePercent(
                CustomFontScalePercent);
            MainGaugeColorR = Mathf.Clamp(MainGaugeColorR, 0, 255);
            MainGaugeColorG = Mathf.Clamp(MainGaugeColorG, 0, 255);
            MainGaugeColorB = Mathf.Clamp(MainGaugeColorB, 0, 255);
            MainGaugeValueColorR = Mathf.Clamp(MainGaugeValueColorR, 0, 255);
            MainGaugeValueColorG = Mathf.Clamp(MainGaugeValueColorG, 0, 255);
            MainGaugeValueColorB = Mathf.Clamp(MainGaugeValueColorB, 0, 255);
            DebugKey1 = SanitizeKeyCode(DebugKey1, KeyCode.LeftShift);
            DebugKey2 = SanitizeKeyCode(DebugKey2, KeyCode.F3);
            SightreadKey1 = SanitizeKeyCode(SightreadKey1, KeyCode.LeftShift);
            SightreadKey2 = SanitizeKeyCode(SightreadKey2, KeyCode.P);
            SightreadKey3 = SanitizeKeyCode(SightreadKey3, KeyCode.Alpha1);
            SightreadKey4 = SanitizeKeyCode(SightreadKey4, KeyCode.Alpha2);
            SightreadKey5 = SanitizeKeyCode(SightreadKey5, KeyCode.Alpha3);
            XPlanetGaugeKey = SanitizeKeyCode(XPlanetGaugeKey, KeyCode.X);
            NoFailDisableKey = SanitizeKeyCode(NoFailDisableKey, KeyCode.N);
            for (int i = 1; i <= 5; i++)
            {
                for (int j = 1; j < i; j++)
                {
                    if (GetSightreadKey(i) == GetSightreadKey(j))
                    {
                        ResetSightreadKeys();
                        i = 6;
                        break;
                    }
                }
            }
            ResolveActionKeyConflicts();
            HealthSkinImagePath = HealthSkinImagePath ?? string.Empty;
            FrameSkinImagePath = FrameSkinImagePath ?? string.Empty;
            CustomFontFilePath = CustomFontFilePath ?? string.Empty;
            if (!Enum.IsDefined(typeof(PlanetGaugeFontMode), FontMode))
            {
                FontMode = PlanetGaugeFontMode.Default;
            }
            if (!Enum.IsDefined(typeof(GaugeSkinFillDirection), SkinFillDirection))
            {
                SkinFillDirection = GaugeSkinFillDirection.Horizontal;
            }
            if (!Enum.IsDefined(typeof(PlanetGaugeLanguage), Language))
            {
                Language = LocalizedStrings.DetectGameLanguage();
            }
            FrameSkinOffsetX = SanitizeFloat(
                FrameSkinOffsetX,
                0f,
                -FrameOffsetLimit,
                FrameOffsetLimit);
            FrameSkinOffsetY = SanitizeFloat(
                FrameSkinOffsetY,
                0f,
                -FrameOffsetLimit,
                FrameOffsetLimit);
        }

        internal bool IsEditorGuidePending
        {
            get { return EditorGuideVersion < CurrentEditorGuideVersion; }
        }

        internal void MarkEditorGuideCompleted()
        {
            EditorGuideVersion = CurrentEditorGuideVersion;
        }

        private void MigrateHudTextDefaultsIfNeeded()
        {
            if (HudTextDefaultsVersion >= CurrentHudTextDefaultsVersion)
            {
                return;
            }

            // 구버전 기본값만 갱신 / 사용자가 바꾼 값은 유지
            if (HudTextDefaultsVersion < 1)
            {
                if (Mathf.Approximately(AttributeTextSizePercent, 100f))
                {
                    AttributeTextSizePercent = DefaultAttributeTextSizePercent;
                }

                if (Mathf.Approximately(RateTokenSizePercent, 100f))
                {
                    RateTokenSizePercent = DefaultRateTokenSizePercent;
                }
            }

            if (HudTextDefaultsVersion < 2)
            {
                if (Mathf.Approximately(MainGaugeWidthPercent, 83f))
                {
                    MainGaugeWidthPercent = DefaultMainGaugeWidthPercent;
                }

                if (Mathf.Approximately(MainGaugeValueSizePercent, 111f))
                {
                    MainGaugeValueSizePercent = DefaultMainGaugeValueSizePercent;
                }
            }

            HudTextDefaultsVersion = CurrentHudTextDefaultsVersion;
        }

        internal void InitializeLanguageFromGameIfNeeded()
        {
            if (LanguageInitialized || !RDString.initialized)
            {
                return;
            }

            Language = LocalizedStrings.DetectGameLanguage();
            LanguageInitialized = true;
            LocalizedStrings.NotifyLanguageChanged();
        }

        private void DrawLanguageSelector()
        {
            int selected = Language == PlanetGaugeLanguage.Korean ? 0 : 1;
            int next = GUILayout.SelectionGrid(
                selected,
                LanguageLabels,
                2,
                GUILayout.Width(220f));
            PlanetGaugeLanguage nextLanguage = next == 0
                ? PlanetGaugeLanguage.Korean
                : PlanetGaugeLanguage.English;
            if (nextLanguage != Language)
            {
                Language = nextLanguage;
                LanguageInitialized = true;
                LocalizedStrings.NotifyLanguageChanged();
            }

            DrawAttributeDisplayLanguageToggle();
        }

        private void DrawLinkButtons()
        {
            GUILayout.BeginHorizontal();
            DrawLinkButton(LocalizedStrings.WebsiteLink, WebsiteUrl);
            DrawLinkButton(LocalizedStrings.DiscordLink, DiscordUrl);
            DrawLinkButton(
                LocalizedStrings.GuideLink,
                Language == PlanetGaugeLanguage.Korean ? KoreanGuideUrl : EnglishGuideUrl);
            GUILayout.EndHorizontal();
        }

        private static void DrawLinkButton(string label, string url)
        {
            if (GUILayout.Button(label, GUILayout.Width(108f), GUILayout.Height(24f)))
            {
                Application.OpenURL(url);
            }
        }

        private void DrawAttributeDisplayLanguageToggle()
        {
            if (Language != PlanetGaugeLanguage.Korean)
            {
                return;
            }

            GUILayout.Space(4f);
            bool next = GUILayout.Toggle(
                TranslateAttributeDisplayToKorean,
                LocalizedStrings.TranslateAttributeDisplay);
            if (next == TranslateAttributeDisplayToKorean)
            {
                return;
            }

            TranslateAttributeDisplayToKorean = next;
            LocalizedStrings.NotifyAttributeDisplayLanguageChanged();
        }

        private void RefreshSkinFillDirectionLabels()
        {
            if (skinFillDirectionLabels != null
                && skinFillDirectionLabelsRevision == LocalizedStrings.Revision)
            {
                return;
            }

            skinFillDirectionLabels = new[]
            {
                LocalizedStrings.HorizontalFill,
                LocalizedStrings.VerticalFill
            };
            skinFillDirectionLabelsRevision = LocalizedStrings.Revision;
        }

        private void RefreshFontModeLabels()
        {
            if (fontModeLabels != null
                && fontModeLabelsRevision == LocalizedStrings.Revision)
            {
                return;
            }

            fontModeLabels = new[]
            {
                LocalizedStrings.FontModeDefault,
                LocalizedStrings.FontModeAdofai,
                LocalizedStrings.FontModeCustom
            };
            fontModeLabelsRevision = LocalizedStrings.Revision;
        }

        private string GetCurrentFontDisplayName()
        {
            switch (GaugeHudFontManager.ResolveEffectiveFontMode(this))
            {
                case PlanetGaugeFontMode.Adofai:
                    return LocalizedStrings.CurrentFontAdofaiName;
                case PlanetGaugeFontMode.Custom:
                    return GetDisplayFontName(CustomFontFilePath);
                case PlanetGaugeFontMode.Default:
                default:
                    return LocalizedStrings.CurrentFontDefaultName;
            }
        }

        internal Color32 GetMainGaugeColor()
        {
            // Sanitize 이후에만 호출
            return new Color32(
                (byte)MainGaugeColorR,
                (byte)MainGaugeColorG,
                (byte)MainGaugeColorB,
                255);
        }

        internal Color32 GetMainGaugeValueColor()
        {
            return new Color32(
                (byte)MainGaugeValueColorR,
                (byte)MainGaugeValueColorG,
                (byte)MainGaugeValueColorB,
                255);
        }

        private static float DrawFloatSlider(
            string label,
            float value,
            float minimum,
            float maximum,
            string suffix = "")
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(90f));
            float result = GUILayout.HorizontalSlider(
                value,
                minimum,
                maximum,
                GUILayout.Width(320f));
            GUILayout.Label(
                Mathf.RoundToInt(result) + suffix,
                GUILayout.Width(56f));
            GUILayout.EndHorizontal();
            return result;
        }

        private static float DrawPositionSlider(
            string label,
            float value,
            ref string input,
            string controlName,
            float minimum,
            float maximum)
        {
            bool focused = string.Equals(
                GUI.GetNameOfFocusedControl(),
                controlName,
                StringComparison.Ordinal);
            if (input == null || !focused)
            {
                input = value.ToString("0.###", CultureInfo.InvariantCulture);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(90f));

            bool previousChanged = GUI.changed;
            GUI.changed = false;
            float sliderValue = Mathf.Clamp(
                value,
                minimum,
                maximum);
            float sliderResult = GUILayout.HorizontalSlider(
                sliderValue,
                minimum,
                maximum,
                GUILayout.Width(240f));
            bool sliderChanged = GUI.changed;
            GUI.changed = previousChanged || sliderChanged;
            if (sliderChanged)
            {
                value = sliderResult;
                input = value.ToString("0.###", CultureInfo.InvariantCulture);
            }

            GUI.SetNextControlName(controlName);
            input = GUILayout.TextField(input, GUILayout.Width(82f));
            GUILayout.Label(LocalizedStrings.PixelUnit, GUILayout.Width(28f));
            GUILayout.EndHorizontal();

            float parsed;
            if (float.TryParse(
                input,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out parsed))
            {
                return SanitizePositionFloat(parsed, value);
            }

            return value;
        }

        private static float DrawCustomFontScaleSlider(
            string label,
            float value,
            ref string input,
            string controlName)
        {
            bool focused = string.Equals(
                GUI.GetNameOfFocusedControl(),
                controlName,
                StringComparison.Ordinal);
            if (input == null || !focused)
            {
                input = value.ToString("0.#", CultureInfo.InvariantCulture);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(110f));

            bool previousChanged = GUI.changed;
            GUI.changed = false;
            float sliderValue = Mathf.Clamp(
                value,
                GaugeHudFontManager.MinCustomFontScalePercent,
                GaugeHudFontManager.MaxCustomFontScalePercent);
            float sliderResult = GUILayout.HorizontalSlider(
                sliderValue,
                GaugeHudFontManager.MinCustomFontScalePercent,
                GaugeHudFontManager.MaxCustomFontScalePercent,
                GUILayout.Width(240f));
            bool sliderChanged = GUI.changed;
            GUI.changed = previousChanged || sliderChanged;
            if (sliderChanged)
            {
                value = Mathf.Round(sliderResult * 10f) / 10f;
                input = value.ToString("0.#", CultureInfo.InvariantCulture);
            }

            GUI.SetNextControlName(controlName);
            input = GUILayout.TextField(input, GUILayout.Width(64f));
            GUILayout.Label(
                "% (scale: " + (value / 100f).ToString("0.000", CultureInfo.InvariantCulture) + ")",
                GUILayout.Width(120f));
            GUILayout.EndHorizontal();

            float parsed;
            if (float.TryParse(
                input,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out parsed))
            {
                return GaugeHudFontManager.SanitizeCustomFontScalePercent(parsed);
            }

            return value;
        }

        private void DrawCategoryHeading(string title)
        {
            if (categoryHeadingStyle == null || categoryHeadingSkin != GUI.skin)
            {
                categoryHeadingSkin = GUI.skin;
                categoryHeadingStyle = new GUIStyle(GUI.skin.label);
                categoryHeadingStyle.fontSize = Math.Max(18, GUI.skin.label.fontSize + 4);
            }
            GUILayout.Label(title, categoryHeadingStyle);
        }

        private static void DrawResultsTransparencyWarning(bool enabled)
        {
            if (!enabled)
            {
                return;
            }

            Color previousColor = GUI.contentColor;
            GUI.contentColor = new Color(1f, 0.72f, 0.2f, 1f);
            GUILayout.Label(LocalizedStrings.ResultsTransparencyWarning);
            GUI.contentColor = previousColor;
        }

        private bool DrawCategoryVisibilityHeader(string title, bool visible)
        {
            GUILayout.BeginHorizontal();
            DrawCategoryHeading(title);
            visible = GUILayout.Toggle(visible, LocalizedStrings.SettingsVisibility);
            GUILayout.EndHorizontal();
            return visible;
        }

        private GUIStyle GetBoldLabelStyle()
        {
            if (boldLabelStyle == null || boldLabelSkin != GUI.skin)
            {
                boldLabelSkin = GUI.skin;
                boldLabelStyle = new GUIStyle(GUI.skin.label);
                boldLabelStyle.fontStyle = FontStyle.Bold;
            }

            return boldLabelStyle;
        }

        private GUIStyle GetPlainLabelStyle()
        {
            if (plainLabelStyle == null || plainLabelSkin != GUI.skin)
            {
                plainLabelSkin = GUI.skin;
                plainLabelStyle = new GUIStyle(GUI.skin.label);
                plainLabelStyle.richText = false;
                plainLabelStyle.wordWrap = true;
            }

            return plainLabelStyle;
        }

        private void DrawMapSettingsTransferSection()
        {
            MapSettingsTransferVisible = DrawCategoryVisibilityHeader(
                LocalizedStrings.MapSettingsTransferCategory,
                MapSettingsTransferVisible);
            if (!MapSettingsTransferVisible)
            {
                return;
            }

            Color noticeColor = GUI.contentColor;
            GUI.contentColor = new Color(1f, 0.72f, 0.2f, 1f);
            GUILayout.Label(LocalizedStrings.MapSettingsTransferNotice);
            GUI.contentColor = noticeColor;

            MapSettingsAvailabilityReason availability;
            bool canOperate = PlanetGaugeMapSettingsTransfer.CanOperateInEditor(out availability);
            if (!canOperate)
            {
                string hint = PlanetGaugeMapSettingsTransfer.GetAvailabilityHint(availability);
                if (!string.IsNullOrWhiteSpace(hint))
                {
                    GUILayout.Label(hint);
                }
            }

            bool previousGuiEnabled = GUI.enabled;
            GUI.enabled = previousGuiEnabled && canOperate;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(LocalizedStrings.ExportMapSettingsButton, GUILayout.Width(200f)))
            {
                PlanetGaugeMapSettingsTransfer.ExportCurrentMap();
            }

            if (GUILayout.Button(LocalizedStrings.ImportMapSettingsButton, GUILayout.Width(200f)))
            {
                PlanetGaugeMapSettingsTransfer.ImportIntoCurrentMap();
            }
            GUILayout.EndHorizontal();
            GUI.enabled = previousGuiEnabled;

            if (canOperate)
            {
                string lastMessage = PlanetGaugeMapSettingsTransfer.LastMessage;
                if (!string.IsNullOrWhiteSpace(lastMessage))
                {
                    GUILayout.Label(lastMessage, GetPlainLabelStyle());
                }

                string lastWarning = PlanetGaugeMapSettingsTransfer.LastWarning;
                if (!string.IsNullOrWhiteSpace(lastWarning))
                {
                    Color previousColor = GUI.contentColor;
                    GUI.contentColor = new Color(1f, 0.72f, 0.2f, 1f);
                    GUILayout.Label(
                        LocalizedStrings.Format(LocalizedStrings.Warning, lastWarning),
                        GetPlainLabelStyle());
                    GUI.contentColor = previousColor;
                }
            }
        }

        internal string GetDebugShortcutCombo()
        {
            return FormatSightreadKey(SightreadKey1)
                + "+" + FormatSightreadKey(SightreadKey2)
                + "+" + FormatSightreadKey(DebugKey2);
        }

        /// 공통 키 2개 + 동작 키 표기 / 동작 키가 여럿이면 "/"로 구분
        private string FormatShortcut(params KeyCode[] actionKeys)
        {
            string[] names = new string[actionKeys.Length];
            for (int i = 0; i < actionKeys.Length; i++)
                names[i] = FormatSightreadKey(actionKeys[i]);
            return FormatSightreadKey(SightreadKey1)
                + " + " + FormatSightreadKey(SightreadKey2)
                + " + " + string.Join("/", names);
        }

        private void DrawShortcutsSection()
        {
            DrawShortcutRow(LocalizedStrings.ShortcutCommonKeys, false, ShortcutSlot.Common1, ShortcutSlot.Common2);
            DrawShortcutRow(LocalizedStrings.XPlanetGaugeMode, true, ShortcutSlot.XPlanetGauge);
            DrawShortcutRow(LocalizedStrings.NoFailDisableMode, true, ShortcutSlot.NoFail);
            DrawShortcutRow(LocalizedStrings.SightreadMode, true,
                ShortcutSlot.Sightread1, ShortcutSlot.Sightread2, ShortcutSlot.Sightread3);
            DrawShortcutRow(LocalizedStrings.ShortcutDebug, true, ShortcutSlot.Debug);

            if (captureSlot == ShortcutSlot.None)
                return;

            Color previousColor = GUI.contentColor;
            if (captureConflict)
                GUI.contentColor = new Color(1f, 0.72f, 0.2f, 1f);
            GUILayout.Label(captureConflict ? LocalizedStrings.ShortcutKeysMustDiffer : LocalizedStrings.PressNewKey);
            GUI.contentColor = previousColor;
            HandleShortcutCapture();
        }

        /// 이름 · 현재 키 버튼(누르면 변경) · 초기화 한 줄
        private void DrawShortcutRow(string name, bool showCommonKeys, params ShortcutSlot[] slots)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, GUILayout.Width(170f));
            if (showCommonKeys)
            {
                GUILayout.Label(
                    FormatSightreadKey(SightreadKey1) + " + " + FormatSightreadKey(SightreadKey2) + " +",
                    GUILayout.ExpandWidth(false));
            }

            for (int i = 0; i < slots.Length; i++)
            {
                if (i > 0)
                    GUILayout.Label(showCommonKeys ? "/" : "+", GUILayout.ExpandWidth(false));
                ShortcutSlot slot = slots[i];
                string keyText = captureSlot == slot ? "..." : FormatSightreadKey(GetShortcutKey(slot));
                if (GUILayout.Button(keyText, GUILayout.Width(64f), GUILayout.Height(20f)))
                {
                    captureSlot = slot;
                    captureConflict = false;
                }
            }

            GUILayout.Space(8f);
            if (GUILayout.Button(LocalizedStrings.ResetShortcut, GUILayout.Width(80f), GUILayout.Height(20f)))
            {
                ResetShortcutRow(slots[0]);
                if (Array.IndexOf(slots, captureSlot) >= 0)
                    CancelShortcutCapture();
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }

        private void HandleShortcutCapture()
        {
            Event currentEvent = Event.current;
            if (currentEvent == null || currentEvent.type != EventType.KeyDown)
                return;

            KeyCode pressedKey = currentEvent.keyCode;
            if (pressedKey == KeyCode.None)
                return;

            currentEvent.Use();
            if (pressedKey == KeyCode.Escape)
            {
                CancelShortcutCapture();
                return;
            }

            // 단축키 8개는 모두 서로 달라야 함
            if (IsShortcutKeyInUse(pressedKey, captureSlot))
            {
                captureConflict = true;
                return;
            }

            SetShortcutKey(captureSlot, pressedKey);
            CancelShortcutCapture();
        }

        private void CancelShortcutCapture()
        {
            captureSlot = ShortcutSlot.None;
            captureConflict = false;
        }

        private bool IsShortcutKeyInUse(KeyCode key, ShortcutSlot except)
        {
            for (ShortcutSlot slot = ShortcutSlot.Common1; slot <= ShortcutSlot.Debug; slot++)
            {
                if (slot != except && GetShortcutKey(slot) == key)
                    return true;
            }
            return false;
        }

        private KeyCode GetShortcutKey(ShortcutSlot slot)
        {
            switch (slot)
            {
                case ShortcutSlot.Common1: return SightreadKey1;
                case ShortcutSlot.Common2: return SightreadKey2;
                case ShortcutSlot.Sightread1: return SightreadKey3;
                case ShortcutSlot.Sightread2: return SightreadKey4;
                case ShortcutSlot.Sightread3: return SightreadKey5;
                case ShortcutSlot.XPlanetGauge: return XPlanetGaugeKey;
                case ShortcutSlot.NoFail: return NoFailDisableKey;
                case ShortcutSlot.Debug: return DebugKey2;
                default: return KeyCode.None;
            }
        }

        private void SetShortcutKey(ShortcutSlot slot, KeyCode key)
        {
            switch (slot)
            {
                case ShortcutSlot.Common1: SightreadKey1 = key; break;
                case ShortcutSlot.Common2: SightreadKey2 = key; break;
                case ShortcutSlot.Sightread1: SightreadKey3 = key; break;
                case ShortcutSlot.Sightread2: SightreadKey4 = key; break;
                case ShortcutSlot.Sightread3: SightreadKey5 = key; break;
                case ShortcutSlot.XPlanetGauge: XPlanetGaugeKey = key; break;
                case ShortcutSlot.NoFail: NoFailDisableKey = key; break;
                case ShortcutSlot.Debug: DebugKey2 = key; break;
            }
        }

        private void ResetShortcutRow(ShortcutSlot firstSlot)
        {
            switch (firstSlot)
            {
                case ShortcutSlot.Common1:
                    ResetCommonKeys();
                    break;
                case ShortcutSlot.Sightread1:
                    ResetSightreadActionKeys();
                    break;
                case ShortcutSlot.XPlanetGauge:
                    XPlanetGaugeKey = FindAvailableActionKey(KeyCode.X, DebugKey2, NoFailDisableKey);
                    break;
                case ShortcutSlot.NoFail:
                    NoFailDisableKey = FindAvailableActionKey(KeyCode.N, DebugKey2, XPlanetGaugeKey);
                    break;
                case ShortcutSlot.Debug:
                    DebugKey2 = FindAvailableActionKey(KeyCode.F3, XPlanetGaugeKey, NoFailDisableKey);
                    break;
            }
        }

        /// 겹치면 디버그 > X > No-Fail 순으로 기존 키 유지
        private void ResolveActionKeyConflicts()
        {
            if (IsSightreadKey(DebugKey2))
                DebugKey2 = FindAvailableActionKey(KeyCode.F3, XPlanetGaugeKey, NoFailDisableKey);
            if (IsSightreadKey(XPlanetGaugeKey) || XPlanetGaugeKey == DebugKey2)
                XPlanetGaugeKey = FindAvailableActionKey(KeyCode.X, DebugKey2, NoFailDisableKey);
            if (IsSightreadKey(NoFailDisableKey)
                || NoFailDisableKey == DebugKey2
                || NoFailDisableKey == XPlanetGaugeKey)
                NoFailDisableKey = FindAvailableActionKey(KeyCode.N, DebugKey2, XPlanetGaugeKey);
        }

        private bool IsSightreadKey(KeyCode key)
        {
            for (int slot = 1; slot <= 5; slot++)
            {
                if (GetSightreadKey(slot) == key) return true;
            }
            return false;
        }

        private KeyCode FindAvailableActionKey(KeyCode preferred, params KeyCode[] otherActionKeys)
        {
            if (!IsSightreadKey(preferred) && Array.IndexOf(otherActionKeys, preferred) < 0)
                return preferred;
            for (int candidate = (int)KeyCode.F1; candidate <= (int)KeyCode.F12; candidate++)
            {
                KeyCode key = (KeyCode)candidate;
                if (!IsSightreadKey(key) && Array.IndexOf(otherActionKeys, key) < 0) return key;
            }
            return preferred;
        }

        private KeyCode GetSightreadKey(int slot)
        {
            switch (slot)
            {
                case 1: return SightreadKey1;
                case 2: return SightreadKey2;
                case 3: return SightreadKey3;
                case 4: return SightreadKey4;
                default: return SightreadKey5;
            }
        }

        private static string FormatSightreadKey(KeyCode key)
        {
            if (key == KeyCode.LeftShift) return "Shift";
            return key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9
                ? ((int)key - (int)KeyCode.Alpha0).ToString(CultureInfo.InvariantCulture)
                : key.ToString();
        }

        private void SetSightreadKey(int slot, KeyCode key)
        {
            switch (slot)
            {
                case 1: SightreadKey1 = key; break;
                case 2: SightreadKey2 = key; break;
                case 3: SightreadKey3 = key; break;
                case 4: SightreadKey4 = key; break;
                case 5: SightreadKey5 = key; break;
            }
        }

        private void ResetSightreadKeys()
        {
            SightreadKey1 = KeyCode.LeftShift;
            SightreadKey2 = KeyCode.P;
            SightreadKey3 = KeyCode.Alpha1;
            SightreadKey4 = KeyCode.Alpha2;
            SightreadKey5 = KeyCode.Alpha3;
        }

        private void ResetCommonKeys()
        {
            SightreadKey1 = KeyCode.LeftShift;
            SightreadKey2 = KeyCode.P;
            for (int slot = 3; slot <= 5; slot++)
            {
                KeyCode key = GetSightreadKey(slot);
                if (key == SightreadKey1 || key == SightreadKey2)
                    SetSightreadKey(slot, FindAvailableSightreadKey(
                        SightreadDefaultActionKeys[slot - 3], slot));
            }
            ResolveActionKeyConflicts();
        }

        private void ResetSightreadActionKeys()
        {
            SightreadKey3 = KeyCode.None;
            SightreadKey4 = KeyCode.None;
            SightreadKey5 = KeyCode.None;
            for (int slot = 3; slot <= 5; slot++)
                SetSightreadKey(slot, FindAvailableSightreadKey(
                    SightreadDefaultActionKeys[slot - 3], slot));
        }

        private KeyCode FindAvailableSightreadKey(KeyCode preferred, int slot)
        {
            if (IsAvailableSightreadKey(preferred, slot)) return preferred;
            for (int candidate = (int)KeyCode.F1; candidate <= (int)KeyCode.F12; candidate++)
            {
                KeyCode key = (KeyCode)candidate;
                if (IsAvailableSightreadKey(key, slot)) return key;
            }
            return GetSightreadKey(slot);
        }

        private bool IsAvailableSightreadKey(KeyCode key, int slot)
        {
            if (key == KeyCode.None || key == DebugKey2 || key == XPlanetGaugeKey
                || key == NoFailDisableKey)
                return false;
            for (int i = 1; i <= 5; i++)
            {
                if (i != slot && GetSightreadKey(i) == key) return false;
            }
            return true;
        }

        private static float DrawFloatField(
            string label,
            float value,
            ref string input,
            string controlName)
        {
            bool focused = string.Equals(
                GUI.GetNameOfFocusedControl(),
                controlName,
                StringComparison.Ordinal);
            if (input == null || !focused)
            {
                input = value.ToString("0.###", CultureInfo.InvariantCulture);
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(90f));
            GUI.SetNextControlName(controlName);
            input = GUILayout.TextField(input, GUILayout.Width(160f));
            GUILayout.Label(LocalizedStrings.PixelUnit, GUILayout.Width(32f));
            GUILayout.EndHorizontal();

            float parsed;
            if (float.TryParse(
                input,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out parsed))
            {
                return SanitizeFloat(
                    parsed,
                    value,
                    -FrameOffsetLimit,
                    FrameOffsetLimit);
            }

            return value;
        }

        private static int DrawColorSlider(string label, int value)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(90f));
            float result = GUILayout.HorizontalSlider(
                value,
                0f,
                255f,
                GUILayout.Width(320f));
            int rounded = Mathf.RoundToInt(result);
            GUILayout.Label(rounded.ToString(), GUILayout.Width(56f));
            GUILayout.EndHorizontal();
            return rounded;
        }

        private static string GetDisplayFontName(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return LocalizedStrings.None;
            }

            try
            {
                string nameWithoutExtension = Path.GetFileNameWithoutExtension(path);
                if (!string.IsNullOrWhiteSpace(nameWithoutExtension))
                {
                    return nameWithoutExtension;
                }
            }
            catch
            {
            }

            return GetDisplayFileName(path);
        }

        private static string GetDisplayFileName(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return LocalizedStrings.None;
            }

            try
            {
                return Path.GetFileName(path);
            }
            catch
            {
                return path;
            }
        }

        private static float SanitizeFloat(
            float value,
            float fallback,
            float minimum,
            float maximum)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                value = fallback;
            }

            return Mathf.Clamp(value, minimum, maximum);
        }

        private static float SanitizePositionFloat(float value, float fallback)
        {
            return float.IsNaN(value) || float.IsInfinity(value)
                ? fallback
                : value;
        }

        private static KeyCode SanitizeKeyCode(KeyCode value, KeyCode fallback)
        {
            return value != KeyCode.None && Enum.IsDefined(typeof(KeyCode), value)
                ? value
                : fallback;
        }
    }
}
