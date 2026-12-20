using System;
using System.Collections.Generic;
using ADOFAI;
using ADOFAI.LevelEditor.Controls;
using HarmonyLib;

namespace PlanetGauge
{
    /// 부가 기능별 게임 API 확인 / 없으면 해당 기능만 끄고 게이지는 계속 동작
    internal static class PlanetGaugeFeatures
    {
        private static bool? customEvents;
        private static bool? conditionalEvents;
        private static bool? decorationSkin;
        private static bool? mapSettingsTransfer;
        private static bool? requiredMods;
        private static bool? editorFloorLock;

        internal static bool CustomEvents
        {
            get { return Check(ref customEvents, "커스텀 이벤트", ValidateCustomEvents); }
        }

        internal static bool ConditionalEvents
        {
            get { return CustomEvents && Check(ref conditionalEvents, "조건부 이벤트", ValidateConditionalEvents); }
        }

        internal static bool DecorationSkin
        {
            get { return CustomEvents && Check(ref decorationSkin, "장식 스킨", ValidateDecorationSkin); }
        }

        internal static bool MapSettingsTransfer
        {
            get { return CustomEvents && Check(ref mapSettingsTransfer, ".plgg 설정 전송", ValidateMapSettingsTransfer); }
        }

        internal static bool RequiredMods
        {
            get { return Check(ref requiredMods, "requiredMods 연동", ValidateRequiredMods); }
        }

        internal static bool EditorFloorLock
        {
            get { return Check(ref editorFloorLock, "단축키 입력 중 길 생성 차단", ValidateEditorFloorLock); }
        }

        private static bool Check(ref bool? cache, string featureName, Action validate)
        {
            if (cache.HasValue)
            {
                return cache.Value;
            }

            try
            {
                validate();
                cache = true;
            }
            catch (Exception exception)
            {
                cache = false;
                if (Main.Logger != null)
                {
                    Main.Logger.Warning(
                        "[기능 비활성] 이 게임 버전에서는 " + featureName
                        + " 기능을 사용할 수 없어 끄고 계속합니다: " + exception.Message);
                }
            }

            return cache.Value;
        }

        private static void ValidateCustomEvents()
        {
            RequireMethod(typeof(ADOStartup), nameof(ADOStartup.SetupLevelEventsInfo), Type.EmptyTypes);
            RequireMethod(typeof(scnEditor), nameof(scnEditor.LoadEditorProperties), Type.EmptyTypes);
            RequireMethod(typeof(scnEditor), nameof(scnEditor.GetFloorEvents), new[] { typeof(int), typeof(LevelEventType) });
            RequireMethod(typeof(InspectorPanel), nameof(InspectorPanel.ShowTabsForFloor), new[] { typeof(int) });
            RequireMethod(typeof(ADOFAI.PropertyInfo), nameof(ADOFAI.PropertyInfo.Validate), new[] { typeof(float) });
            RequireMethod(
                typeof(ADOFAI.PropertyInfo),
                nameof(ADOFAI.PropertyInfo.CheckIfShown),
                new[] { typeof(LevelEvent), typeof(string) });
            RequireMethod(
                typeof(PropertiesPanel),
                nameof(PropertiesPanel.RenderControl),
                new[] { typeof(string), typeof(ADOFAI.PropertyInfo) });
            RequireMethod(typeof(PropertyControl), nameof(PropertyControl.OnValueChange), Type.EmptyTypes);
            RequireMethod(typeof(PropertyControl), nameof(PropertyControl.UpdateEnabled), Type.EmptyTypes);
            RequireMethod(typeof(PropertyControl_Toggle), nameof(PropertyControl_Toggle.SelectVar), new[] { typeof(string) });
            RequireMethod(typeof(scnGame), nameof(scnGame.ApplyEvent), ApplyEventParameters);
            RequireMethod(typeof(scnGame), nameof(scnGame.Play), new[] { typeof(int), typeof(bool) });
            RequireMethod(typeof(scrVfxPlus), nameof(scrVfxPlus.ScrubToTime), new[] { typeof(float) });
            RequireMethod(
                typeof(LevelEvent),
                nameof(LevelEvent.Decode),
                new[] { typeof(Dictionary<string, object>), typeof(string), typeof(bool) });
            RequireMethod(typeof(LevelEvent), nameof(LevelEvent.Encode), new[] { typeof(bool) });
            RequireMethod(
                typeof(RDString),
                nameof(RDString.GetWithCheck),
                new[] { typeof(string), typeof(bool).MakeByRefType(), typeof(Dictionary<string, object>) });
            if (PlanetGaugeLevelEventRegistry.FindParseEnumMethod() == null)
            {
                throw new MissingMethodException("RDUtils.ParseEnum<LevelEventType>을 찾을 수 없습니다.");
            }

            if (PlanetGaugeLevelEventRegistry.FindLevelEventConstructor() == null)
            {
                throw new MissingMethodException("LevelEvent 생성자를 찾을 수 없습니다.");
            }
        }

        private static void ValidateConditionalEvents()
        {
            RequireMethod(
                typeof(scnGame),
                nameof(scnGame.ApplyEventsToFloors),
                new[] { typeof(List<scrFloor>), typeof(LevelData), typeof(scrLevelMaker), typeof(List<LevelEvent>) });
            RequireMethod(
                typeof(scnGame),
                nameof(scnGame.PrepVfx),
                new[] { typeof(List<scrFloor>), typeof(int), typeof(List<LevelEvent>), typeof(bool) });
            RequireMethod(typeof(ffxPlusBase), nameof(ffxPlusBase.StartEffect), new[] { typeof(scrPlanet) });
            RequireMethod(typeof(ffxPlusBase), nameof(ffxPlusBase.StartEffectWithOffset), new[] { typeof(scrPlanet) });
            RequireField(typeof(ffxPlusBase), nameof(ffxPlusBase.runManually));
            RequireField(typeof(ffxPlusBase), nameof(ffxPlusBase.sourceLevelEvent));
            RequireField(typeof(ffxPlusBase), nameof(ffxPlusBase.degreeOffset));
            RequireMethod(typeof(RDUtils), nameof(RDUtils.IsNoneConditionalTag), new[] { typeof(string) });
        }

        private static void ValidateDecorationSkin()
        {
            RequireMethod(typeof(scrDecorationManager), "LateUpdate", Type.EmptyTypes);
            RequireMethod(typeof(scrVisualDecoration), nameof(scrVisualDecoration.UpdateShader), new[] { typeof(bool) });
        }

        private static void ValidateMapSettingsTransfer()
        {
            RequireMethod(typeof(scnEditor), nameof(scnEditor.ApplyEventsToFloors), Type.EmptyTypes);
            RequireMethod(typeof(scnEditor), nameof(scnEditor.DecideInspectorTabsAtSelected), Type.EmptyTypes);
            RequireMethod(typeof(scnEditor), nameof(scnEditor.ShowEventIndicators), new[] { typeof(scrFloor) });
            RequireMethod(typeof(InspectorPanel), nameof(InspectorPanel.HideAllInspectorTabs), Type.EmptyTypes);
            if (AccessTools.Constructor(
                    typeof(SaveStateScope),
                    new[] { typeof(scnEditor), typeof(bool), typeof(bool), typeof(bool) }) == null)
            {
                throw new MissingMethodException("SaveStateScope(scnEditor, bool, bool, bool) 생성자를 찾을 수 없습니다.");
            }
        }

        private static void ValidateRequiredMods()
        {
            RequireMethod(typeof(scnEditor), nameof(scnEditor.SaveLevel), null);
            RequireMethod(typeof(scnEditor), nameof(scnEditor.SaveLevelAs), null);
            RequireMethod(typeof(RDEditorUtils), nameof(RDEditorUtils.CheckModsDependency), new[] { typeof(object[]) });
        }

        private static void ValidateEditorFloorLock()
        {
            RequireMethod(
                typeof(scnEditor),
                nameof(scnEditor.CreateFloorWithCharOrAngle),
                new[] { typeof(float), typeof(char), typeof(bool), typeof(bool) });
        }

        internal static readonly Type[] ApplyEventParameters =
        {
            typeof(LevelEvent),
            typeof(float),
            typeof(float),
            typeof(List<scrFloor>),
            typeof(float),
            typeof(int?)
        };

        private static void RequireMethod(Type type, string name, Type[] parameterTypes)
        {
            PlanetGaugeEventRegistration.RequireMethod(type, name, parameterTypes);
        }

        internal static void RequireField(Type type, string name)
        {
            if (AccessTools.Field(type, name) == null)
            {
                throw new MissingFieldException(
                    "호환성에 필요한 게임 필드를 찾을 수 없습니다: " + type.FullName + "." + name);
            }
        }
    }
}
