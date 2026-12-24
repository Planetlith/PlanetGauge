using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using ADOFAI;
using HarmonyLib;
using UnityFileDialog;

namespace PlanetGauge
{
    internal enum MapSettingsAvailabilityReason
    {
        Available = 0,
        ModDisabled = 1,
        NotInEditor = 2,
        EditorInPlayMode = 3
    }

    internal enum MapSettingsImportFailureKind
    {
        None = 0,
        FileNotFound = 1,
        InvalidExtension = 2,
        InvalidJsonOrSchema = 3,
        InvalidVersion = 4,
        VersionTooNew = 5,
        NoEvents = 6,
        TileCountInsufficient = 7,
        FileTooLarge = 8,
        TooManyEvents = 9
    }

    internal sealed class ParsedMapSettingsImport
    {
        internal string FileVersion { get; set; }
        internal string LevelName { get; set; }
        internal int TotalFloors { get; set; }
        internal int MaxFloor { get; set; }
        internal List<LevelEvent> Events { get; set; }
        internal bool MapMismatch { get; set; }
    }

    /// SetPlanetGauge 이벤트를 .plgg로 내보내기·가져오기
    /// 이벤트 속성 변경 시 구버전 .plgg 호환 확인
    internal static class PlanetGaugeMapSettingsTransfer
    {
        internal const string FileExtension = ".plgg";
        internal const string FileExtensionNoDot = "plgg";
        internal const int MaxImportFileMegabytes = 4;
        internal const long MaxImportFileBytes = MaxImportFileMegabytes * 1024L * 1024L;
        internal const int MaxImportEventCount = 20000;

        internal const string PlanetGaugeVersionKey = "planetGaugeVersion";
        internal const string LevelNameKey = "levelName";
        internal const string TotalFloorsKey = "totalFloors";
        internal const string MaxFloorKey = "maxFloor";
        internal const string EventsKey = "events";

        private const string FloorKey = "floor";
        private const string EventTypeKey = "eventType";
        private const string ActiveKey = "active";
        private const string VisibleKey = "visible";
        private const string LockedKey = "locked";
        private const string AngleOffsetKey = "angleOffset";
        private const string RemovedAutoTileRecoveryKey = "autoTileRecovery";
        private const string DefaultFallbackFileName = "level";
        private const int MaxStatusFragmentLength = 120;

        private static readonly Regex VersionPattern =
            new Regex(@"^\s*[vV]?(\d{1,9}(?:\.\d{1,9}){1,3})", RegexOptions.CultureInvariant);

        private enum StatusKind
        {
            None = 0,
            ModDisabled = 1,
            NotInEditor = 2,
            EditorInPlayMode = 3,
            ExportNoEvents = 4,
            ExportSucceeded = 5,
            ExportFailed = 6,
            ImportSucceeded = 7,
            ImportFailed = 8,
            ImportFileNotFound = 9,
            ImportInvalidExtension = 10,
            ImportInvalidFormat = 11,
            ImportVersionInvalid = 12,
            ImportVersionTooNew = 13,
            ImportNoEvents = 14,
            ImportTileCountInsufficient = 15,
            ImportFileTooLarge = 16,
            ImportTooManyEvents = 17
        }

        private static readonly string[] PlggExtensions = { FileExtensionNoDot };
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private static StatusKind lastStatusKind;
        private static object[] lastStatusArguments;
        private static bool lastMapMismatchWarning;
        private static TimedNotice lastStatusNotice;
        private static string lastUsedDirectory;

        internal static string LastMessage
        {
            get
            {
                return lastStatusNotice.IsExpired()
                    ? string.Empty
                    : FormatStatusMessage(lastStatusKind, lastStatusArguments);
            }
        }

        internal static string LastWarning
        {
            get
            {
                return lastMapMismatchWarning && !lastStatusNotice.IsExpired()
                    ? LocalizedStrings.MapSettingsImportMapMismatchWarning
                    : string.Empty;
            }
        }

        internal static void ClearMessages()
        {
            lastStatusKind = StatusKind.None;
            lastStatusArguments = null;
            lastMapMismatchWarning = false;
        }

        internal static string GetCurrentModVersion()
        {
            if (!string.IsNullOrWhiteSpace(Main.ModVersion))
            {
                return Main.ModVersion.Trim();
            }

            // UMM 밖에서는 어셈블리 버전 사용
            AssemblyInformationalVersionAttribute infoAttr =
                (AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(
                    typeof(Main).Assembly,
                    typeof(AssemblyInformationalVersionAttribute));
            return infoAttr == null ? string.Empty : infoAttr.InformationalVersion.Trim();
        }

        internal static bool CanOperateInEditor(out MapSettingsAvailabilityReason reason)
        {
            // 게임 API가 없을 때도 사용 불가로 처리
            if (!Main.IsEnabled || !PlanetGaugeFeatures.MapSettingsTransfer)
            {
                reason = MapSettingsAvailabilityReason.ModDisabled;
                return false;
            }

            scnEditor editor = scnEditor.instance;
            if (editor == null
                || editor.customLevel == null
                || editor.levelData == null
                || editor.events == null
                || editor.floors == null
                || editor.floors.Count == 0)
            {
                reason = MapSettingsAvailabilityReason.NotInEditor;
                return false;
            }

            if (editor.playMode)
            {
                reason = MapSettingsAvailabilityReason.EditorInPlayMode;
                return false;
            }

            reason = MapSettingsAvailabilityReason.Available;
            return true;
        }

        internal static string GetAvailabilityHint(MapSettingsAvailabilityReason reason)
        {
            switch (reason)
            {
                case MapSettingsAvailabilityReason.ModDisabled:
                    return LocalizedStrings.MapSettingsTransferUnsupported;
                case MapSettingsAvailabilityReason.NotInEditor:
                    return LocalizedStrings.MapSettingsTransferEditorOnly;
                case MapSettingsAvailabilityReason.EditorInPlayMode:
                    return LocalizedStrings.MapSettingsTransferPlayModeBlocked;
                case MapSettingsAvailabilityReason.Available:
                default:
                    return string.Empty;
            }
        }

        internal static bool ExportCurrentMap()
        {
            MapSettingsAvailabilityReason availability;
            if (!CanOperateInEditor(out availability))
            {
                SetAvailabilityStatus(availability);
                return false;
            }

            scnEditor editor = scnEditor.instance;
            List<LevelEvent> gaugeEvents = CollectSetPlanetGaugeEvents(editor.events);
            if (gaugeEvents.Count == 0)
            {
                SetStatus(StatusKind.ExportNoEvents, false);
                return false;
            }

            string levelPath = editor.customLevel != null ? editor.customLevel.levelPath : null;
            string initialDirectory = ResolveInitialDirectory(levelPath);
            string defaultFileName = ResolveDefaultExportFileName(levelPath);

            string selectedPath;
            try
            {
                selectedPath = FileBrowser.SaveFile(
                    initialDirectory,
                    defaultFileName,
                    LocalizedStrings.PlggFileFilter,
                    PlggExtensions,
                    LocalizedStrings.ExportMapSettingsDialog);
            }
            catch (Exception exception)
            {
                Main.LogException("PlanetGauge 맵 설정 내보내기 파일 선택에 실패했습니다.", exception);
                SetStatus(StatusKind.ExportFailed, false, exception.Message);
                return false;
            }

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return false;
            }

            try
            {
                selectedPath = EnsurePlggExtension(Path.GetFullPath(selectedPath));
                string levelName = editor.levelData.song ?? string.Empty;
                int totalFloors = editor.floors.Count;
                string json = BuildExportJson(
                    GetCurrentModVersion(),
                    levelName,
                    totalFloors,
                    gaugeEvents);

                string directory = Path.GetDirectoryName(selectedPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(selectedPath, json, Utf8NoBom);
                if (!string.IsNullOrEmpty(directory))
                {
                    lastUsedDirectory = directory;
                }

                SetStatus(
                    StatusKind.ExportSucceeded,
                    false,
                    Path.GetFileName(selectedPath),
                    gaugeEvents.Count);
                return true;
            }
            catch (Exception exception)
            {
                Main.LogException("PlanetGauge 맵 설정 내보내기에 실패했습니다.", exception);
                SetStatus(StatusKind.ExportFailed, false, exception.Message);
                return false;
            }
        }

        internal static bool ImportIntoCurrentMap()
        {
            MapSettingsAvailabilityReason availability;
            if (!CanOperateInEditor(out availability))
            {
                SetAvailabilityStatus(availability);
                return false;
            }

            scnEditor editor = scnEditor.instance;
            string levelPath = editor.customLevel != null ? editor.customLevel.levelPath : null;
            string initialDirectory = ResolveInitialDirectory(levelPath);

            string selectedPath;
            try
            {
                selectedPath = FileBrowser.PickFile(
                    initialDirectory,
                    LocalizedStrings.PlggFileFilter,
                    PlggExtensions,
                    LocalizedStrings.ImportMapSettingsDialog);
            }
            catch (Exception exception)
            {
                Main.LogException("PlanetGauge 맵 설정 가져오기 파일 선택에 실패했습니다.", exception);
                SetStatus(StatusKind.ImportFailed, false, exception.Message);
                return false;
            }

            if (string.IsNullOrWhiteSpace(selectedPath))
            {
                return false;
            }

            try
            {
                selectedPath = Path.GetFullPath(selectedPath);
                if (!File.Exists(selectedPath))
                {
                    SetStatus(StatusKind.ImportFileNotFound, false);
                    return false;
                }

                if (!HasPlggExtension(selectedPath))
                {
                    SetStatus(StatusKind.ImportInvalidExtension, false);
                    return false;
                }

                // 파일 창이 열린 동안 씬이 바뀌었을 수 있어 재검사
                if (!CanOperateInEditor(out availability))
                {
                    SetAvailabilityStatus(availability);
                    return false;
                }

                if (!PlanetGaugeLevelEventRegistry.IsRegistered)
                {
                    PlanetGaugeLevelEventRegistry.TryRegister();
                }

                editor = scnEditor.instance;
                string jsonText;
                MapSettingsImportFailureKind failureKind;
                object[] failureArguments;
                if (!TryReadBoundedImportFile(
                    selectedPath,
                    out jsonText,
                    out failureKind,
                    out failureArguments))
                {
                    SetImportFailureStatus(failureKind, failureArguments);
                    return false;
                }

                string currentVersion = GetCurrentModVersion();
                int currentTotalFloors = editor.floors.Count;
                string currentLevelName = editor.levelData.song ?? string.Empty;

                ParsedMapSettingsImport parsed;
                if (!TryParseAndValidateImport(
                    jsonText,
                    currentVersion,
                    currentTotalFloors,
                    currentLevelName,
                    out parsed,
                    out failureKind,
                    out failureArguments))
                {
                    SetImportFailureStatus(failureKind, failureArguments);
                    return false;
                }

                ApplyImportedEventsToEditor(editor, parsed.Events);

                string directory = Path.GetDirectoryName(selectedPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    lastUsedDirectory = directory;
                }

                SetStatus(
                    StatusKind.ImportSucceeded,
                    parsed.MapMismatch,
                    Path.GetFileName(selectedPath),
                    parsed.Events.Count);
                return true;
            }
            catch (Exception exception)
            {
                Main.LogException("PlanetGauge 맵 설정 가져오기에 실패했습니다.", exception);
                SetStatus(StatusKind.ImportFailed, false, exception.Message);
                return false;
            }
        }

        internal static string ResolveDefaultExportFileName(string levelPath)
        {
            string baseName = null;
            if (!string.IsNullOrWhiteSpace(levelPath))
            {
                try
                {
                    baseName = Path.GetFileNameWithoutExtension(levelPath);
                }
                catch (ArgumentException)
                {
                    baseName = null;
                }
            }

            if (!string.IsNullOrWhiteSpace(baseName))
            {
                baseName = SanitizeFileName(baseName);
            }

            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = DefaultFallbackFileName;
            }

            return baseName + FileExtension;
        }

        internal static bool HasPlggExtension(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            try
            {
                return string.Equals(
                    Path.GetExtension(path),
                    FileExtension,
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        internal static string EnsurePlggExtension(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || HasPlggExtension(path))
            {
                return path;
            }

            return path + FileExtension;
        }

        internal static bool TryReadBoundedImportFile(
            string fullPath,
            out string jsonText,
            out MapSettingsImportFailureKind failureKind,
            out object[] failureArguments)
        {
            jsonText = null;
            failureKind = MapSettingsImportFailureKind.None;
            failureArguments = null;

            FileInfo fileInfo = string.IsNullOrWhiteSpace(fullPath) ? null : new FileInfo(fullPath);
            if (fileInfo == null || !fileInfo.Exists)
            {
                failureKind = MapSettingsImportFailureKind.FileNotFound;
                return false;
            }

            if (fileInfo.Length > MaxImportFileBytes)
            {
                failureKind = MapSettingsImportFailureKind.FileTooLarge;
                failureArguments = new object[] { MaxImportFileMegabytes };
                return false;
            }

            jsonText = File.ReadAllText(fullPath, Encoding.UTF8);
            return true;
        }

        /// "v0.3.6M", "0.5.0-beta" 등에서 앞쪽 숫자 2~4개만 비교
        internal static bool TryParseComparableVersion(string raw, out Version parsed)
        {
            parsed = null;
            Match match = raw == null ? Match.Empty : VersionPattern.Match(raw);
            if (!match.Success)
            {
                return false;
            }

            int[] numbers = new int[4];
            string[] parts = match.Groups[1].Value.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
                {
                    return false;
                }
            }

            parsed = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
            return true;
        }

        internal static List<LevelEvent> CollectSetPlanetGaugeEvents(IList<LevelEvent> sourceEvents)
        {
            List<KeyValuePair<int, LevelEvent>> indexed = new List<KeyValuePair<int, LevelEvent>>();
            if (sourceEvents != null)
            {
                for (int i = 0; i < sourceEvents.Count; i++)
                {
                    LevelEvent evnt = sourceEvents[i];
                    if (evnt != null && evnt.eventType == PlanetGaugeLevelEventRegistry.EventType)
                    {
                        indexed.Add(new KeyValuePair<int, LevelEvent>(i, evnt));
                    }
                }
            }

            indexed.Sort((left, right) =>
            {
                int floorCompare = left.Value.floor.CompareTo(right.Value.floor);
                return floorCompare != 0 ? floorCompare : left.Key.CompareTo(right.Key);
            });

            List<LevelEvent> result = new List<LevelEvent>(indexed.Count);
            for (int i = 0; i < indexed.Count; i++)
            {
                result.Add(indexed[i].Value);
            }

            return result;
        }

        internal static string BuildExportJson(
            string modVersion,
            string levelName,
            int totalFloors,
            IList<LevelEvent> events)
        {
            if (events == null || events.Count == 0)
            {
                throw new InvalidOperationException("No SetPlanetGauge events to export.");
            }

            List<LevelEvent> ordered = CollectSetPlanetGaugeEvents(events);
            if (ordered.Count == 0)
            {
                throw new InvalidOperationException("No SetPlanetGauge events to export.");
            }

            List<object> encodedEvents = new List<object>(ordered.Count);
            int maxFloor = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                LevelEvent evnt = ordered[i];
                if (evnt.floor > maxFloor)
                {
                    maxFloor = evnt.floor;
                }

                encodedEvents.Add(EncodeSetPlanetGaugeEvent(evnt));
            }

            Dictionary<string, object> root = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { PlanetGaugeVersionKey, modVersion ?? GetCurrentModVersion() },
                { LevelNameKey, levelName ?? string.Empty },
                { TotalFloorsKey, Math.Max(0, totalFloors) },
                { MaxFloorKey, maxFloor },
                { EventsKey, encodedEvents }
            };

            return PlanetGaugeJson.Serialize(root);
        }

        internal static Dictionary<string, object> EncodeSetPlanetGaugeEvent(LevelEvent levelEvent)
        {
            if (levelEvent == null)
            {
                throw new ArgumentNullException(nameof(levelEvent));
            }

            Dictionary<string, object> encoded = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                { FloorKey, levelEvent.floor },
                { EventTypeKey, PlanetGaugeLevelEventRegistry.EventName }
            };

            if (!levelEvent.active)
            {
                encoded[ActiveKey] = false;
            }

            if (!levelEvent.visible)
            {
                encoded[VisibleKey] = false;
            }

            if (levelEvent.locked)
            {
                encoded[LockedKey] = true;
            }

            Dictionary<string, object> eventData = levelEvent.GetData();
            LevelEventInfo info = PlanetGaugeLevelEventRegistry.EventInfo;
            List<ADOFAI.PropertyInfo> orderedProperties = GetOrderedProperties(info);
            for (int i = 0; i < orderedProperties.Count; i++)
            {
                ADOFAI.PropertyInfo property = orderedProperties[i];
                if (property == null || !property.encode)
                {
                    continue;
                }

                string key = property.name;
                if (string.IsNullOrEmpty(key)
                    || string.Equals(key, RemovedAutoTileRecoveryKey, StringComparison.Ordinal))
                {
                    continue;
                }

                if (property.canBeDisabled && !PlanetGaugeEventRegistration.IsPropertyEnabled(levelEvent, key))
                {
                    continue;
                }

                object value = null;
                if (eventData == null || !eventData.TryGetValue(key, out value) || value == null)
                {
                    value = property.value_default;
                }

                encoded[key] = ConvertPropertyForJson(property, key, value);
            }

            // 직접 편집한 .adofai의 angleOffset 보존
            if (eventData != null)
            {
                object rawAngleOffset;
                float angleOffset;
                if (eventData.TryGetValue(AngleOffsetKey, out rawAngleOffset)
                    && TryConvertToFiniteFloat(rawAngleOffset, out angleOffset)
                    && Math.Abs(angleOffset) > 0f)
                {
                    encoded[AngleOffsetKey] = angleOffset;
                }
            }

            return encoded;
        }

        internal static bool TryParseAndValidateImport(
            string jsonText,
            string currentModVersion,
            int currentTotalFloors,
            string currentLevelName,
            out ParsedMapSettingsImport result,
            out MapSettingsImportFailureKind failureKind,
            out object[] failureArguments)
        {
            result = null;
            failureKind = MapSettingsImportFailureKind.None;
            failureArguments = null;

            object parsedRoot;
            try
            {
                parsedRoot = PlanetGaugeJson.Deserialize(jsonText);
            }
            catch (Exception exception)
            {
                failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                failureArguments = new object[] { exception.Message };
                return false;
            }

            Dictionary<string, object> root = parsedRoot as Dictionary<string, object>;
            if (root == null)
            {
                failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                failureArguments = new object[] { "Root value must be a JSON object." };
                return false;
            }

            object rawVersion;
            string fileVersionText = root.TryGetValue(PlanetGaugeVersionKey, out rawVersion)
                ? rawVersion as string
                : null;
            Version fileVersion;
            if (!TryParseComparableVersion(fileVersionText, out fileVersion))
            {
                failureKind = MapSettingsImportFailureKind.InvalidVersion;
                return false;
            }

            Version currentVersion;
            if (TryParseComparableVersion(currentModVersion, out currentVersion)
                && fileVersion > currentVersion)
            {
                failureKind = MapSettingsImportFailureKind.VersionTooNew;
                failureArguments = new object[] { fileVersionText.Trim(), currentModVersion };
                return false;
            }

            object rawEventsObj;
            if (!root.TryGetValue(EventsKey, out rawEventsObj))
            {
                failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                failureArguments = new object[] { "Missing 'events' array." };
                return false;
            }

            List<object> rawEvents = rawEventsObj as List<object>;
            if (rawEvents == null)
            {
                failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                failureArguments = new object[] { "'events' must be a JSON array." };
                return false;
            }

            if (rawEvents.Count == 0)
            {
                failureKind = MapSettingsImportFailureKind.NoEvents;
                return false;
            }

            if (rawEvents.Count > MaxImportEventCount)
            {
                failureKind = MapSettingsImportFailureKind.TooManyEvents;
                failureArguments = new object[] { MaxImportEventCount };
                return false;
            }

            List<LevelEvent> decodedEvents = new List<LevelEvent>(rawEvents.Count);
            int maxEventFloor = -1;
            for (int i = 0; i < rawEvents.Count; i++)
            {
                Dictionary<string, object> eventDict = rawEvents[i] as Dictionary<string, object>;
                if (eventDict == null)
                {
                    failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                    failureArguments = new object[] { "Event #" + i + " must be a JSON object." };
                    return false;
                }

                LevelEvent decodedEvent;
                string eventError;
                if (!TryDecodeSetPlanetGaugeEvent(eventDict, i, out decodedEvent, out eventError))
                {
                    failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                    failureArguments = new object[] { eventError };
                    return false;
                }

                if (decodedEvent.floor > maxEventFloor)
                {
                    maxEventFloor = decodedEvent.floor;
                }

                decodedEvents.Add(decodedEvent);
            }

            if (currentTotalFloors <= 0 || maxEventFloor >= currentTotalFloors)
            {
                failureKind = MapSettingsImportFailureKind.TileCountInsufficient;
                failureArguments = new object[]
                {
                    maxEventFloor,
                    Math.Max(0, currentTotalFloors - 1),
                    Math.Max(0, currentTotalFloors)
                };
                return false;
            }

            string fileLevelName = string.Empty;
            object rawLevelName;
            if (root.TryGetValue(LevelNameKey, out rawLevelName) && rawLevelName != null)
            {
                string levelNameString = rawLevelName as string;
                if (levelNameString == null)
                {
                    failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                    failureArguments = new object[] { "'levelName' must be a string." };
                    return false;
                }

                fileLevelName = levelNameString;
            }

            int fileTotalFloors = -1;
            object rawTotalFloors;
            if (root.TryGetValue(TotalFloorsKey, out rawTotalFloors) && rawTotalFloors != null)
            {
                int parsedTotalFloors;
                if (!TryConvertToExactInt(rawTotalFloors, out parsedTotalFloors) || parsedTotalFloors < 0)
                {
                    failureKind = MapSettingsImportFailureKind.InvalidJsonOrSchema;
                    failureArguments = new object[] { "'totalFloors' must be a non-negative integer." };
                    return false;
                }

                fileTotalFloors = parsedTotalFloors;
            }

            bool songMismatch = !string.Equals(
                fileLevelName,
                currentLevelName ?? string.Empty,
                StringComparison.Ordinal);
            bool totalFloorsMismatch = fileTotalFloors >= 0 && fileTotalFloors != currentTotalFloors;

            result = new ParsedMapSettingsImport
            {
                FileVersion = fileVersionText.Trim(),
                LevelName = fileLevelName,
                TotalFloors = fileTotalFloors,
                MaxFloor = maxEventFloor,
                Events = decodedEvents,
                MapMismatch = songMismatch || totalFloorsMismatch
            };
            return true;
        }

        internal static bool TryDecodeSetPlanetGaugeEvent(
            Dictionary<string, object> dict,
            int eventIndex,
            out LevelEvent levelEvent,
            out string error)
        {
            levelEvent = null;
            error = null;

            object rawEventType;
            string eventTypeName = dict.TryGetValue(EventTypeKey, out rawEventType)
                ? rawEventType as string
                : null;
            if (!string.Equals(
                eventTypeName,
                PlanetGaugeLevelEventRegistry.EventName,
                StringComparison.OrdinalIgnoreCase))
            {
                error = "Event #" + eventIndex + " must have eventType 'SetPlanetGauge'.";
                return false;
            }

            object rawFloor;
            int floor;
            if (!dict.TryGetValue(FloorKey, out rawFloor)
                || !TryConvertToExactInt(rawFloor, out floor)
                || floor < 0)
            {
                error = "Event #" + eventIndex + " has an invalid floor value.";
                return false;
            }

            bool active = true;
            object rawActive;
            if (dict.TryGetValue(ActiveKey, out rawActive) && rawActive != null)
            {
                if (!TryConvertToBool(rawActive, out active))
                {
                    error = "Event #" + eventIndex + " has an invalid 'active' value.";
                    return false;
                }
            }

            bool visible = true;
            object rawVisible;
            if (dict.TryGetValue(VisibleKey, out rawVisible) && rawVisible != null)
            {
                if (!TryConvertToBool(rawVisible, out visible))
                {
                    error = "Event #" + eventIndex + " has an invalid 'visible' value.";
                    return false;
                }
            }

            bool locked = false;
            object rawLocked;
            if (dict.TryGetValue(LockedKey, out rawLocked) && rawLocked != null)
            {
                if (!TryConvertToBool(rawLocked, out locked))
                {
                    error = "Event #" + eventIndex + " has an invalid 'locked' value.";
                    return false;
                }
            }

            LevelEventInfo info = PlanetGaugeLevelEventRegistry.EventInfo;
            Dictionary<string, object> data = new Dictionary<string, object>(StringComparer.Ordinal);
            Dictionary<string, bool> disabled = new Dictionary<string, bool>(StringComparer.Ordinal);

            foreach (KeyValuePair<string, ADOFAI.PropertyInfo> pair in info.propertiesInfo)
            {
                string key = pair.Key;
                ADOFAI.PropertyInfo property = pair.Value;
                if (property == null)
                {
                    continue;
                }

                if (!property.encode)
                {
                    data[key] = property.value_default;
                    disabled[key] = !property.startEnabled;
                    continue;
                }

                object rawValue;
                if (!dict.TryGetValue(key, out rawValue) || rawValue == null)
                {
                    data[key] = property.value_default;
                    disabled[key] = property.canBeDisabled;
                    continue;
                }

                object convertedValue;
                string valueError;
                if (!TryConvertJsonToProperty(property, key, rawValue, out convertedValue, out valueError))
                {
                    error = "Event #" + eventIndex + " property '" + key + "': " + valueError;
                    return false;
                }

                data[key] = convertedValue;
                disabled[key] = false;
            }

            object rawAngleOffset;
            if (dict.TryGetValue(AngleOffsetKey, out rawAngleOffset) && rawAngleOffset != null)
            {
                float angleOffset;
                if (!TryConvertToFiniteFloat(rawAngleOffset, out angleOffset))
                {
                    error = "Event #" + eventIndex + " has an invalid 'angleOffset' value.";
                    return false;
                }

                data[AngleOffsetKey] = angleOffset;
            }

            levelEvent = new LevelEvent(
                floor,
                PlanetGaugeLevelEventRegistry.EventType,
                info,
                data,
                disabled,
                active,
                visible,
                locked);
            return true;
        }

        private static void ApplyImportedEventsToEditor(
            scnEditor editor,
            List<LevelEvent> importedEvents)
        {
            using (new SaveStateScope(editor, true, true, false))
            {
                for (int i = editor.events.Count - 1; i >= 0; i--)
                {
                    LevelEvent existing = editor.events[i];
                    if (existing != null
                        && existing.eventType == PlanetGaugeLevelEventRegistry.EventType)
                    {
                        editor.events.RemoveAt(i);
                    }
                }

                for (int i = 0; i < importedEvents.Count; i++)
                {
                    editor.events.Add(importedEvents[i]);
                }

                editor.ApplyEventsToFloors();
                RefreshEditorInspector(editor);
            }
        }

        private static void RefreshEditorInspector(scnEditor editor)
        {
            if (editor.SelectionIsSingle()
                && editor.selectedFloors != null
                && editor.selectedFloors.Count == 1
                && editor.selectedFloors[0] != null)
            {
                editor.DecideInspectorTabsAtSelected();
                editor.ShowEventIndicators(editor.selectedFloors[0]);
            }
            else if (editor.levelEventsPanel != null)
            {
                editor.levelEventsPanel.HideAllInspectorTabs();
            }
        }

        private static List<ADOFAI.PropertyInfo> GetOrderedProperties(LevelEventInfo info)
        {
            List<ADOFAI.PropertyInfo> result = new List<ADOFAI.PropertyInfo>();
            if (info == null || info.propertiesInfo == null)
            {
                return result;
            }

            foreach (KeyValuePair<string, ADOFAI.PropertyInfo> pair in info.propertiesInfo)
            {
                if (pair.Value != null)
                {
                    result.Add(pair.Value);
                }
            }

            result.Sort((left, right) =>
            {
                int orderCompare = left.order.CompareTo(right.order);
                return orderCompare != 0
                    ? orderCompare
                    : string.CompareOrdinal(left.name, right.name);
            });
            return result;
        }

        private static object ConvertPropertyForJson(
            ADOFAI.PropertyInfo property,
            string key,
            object value)
        {
            switch (property.type)
            {
                case PropertyType.Bool:
                    bool boolVal;
                    return TryConvertToBool(value, out boolVal)
                        ? (object)boolVal
                        : property.value_default is bool && (bool)property.value_default;
                case PropertyType.Float:
                    float floatVal;
                    if (!TryConvertToFiniteFloat(value, out floatVal))
                    {
                        floatVal = property.value_default is float ? (float)property.value_default : 0f;
                    }
                    return SanitizeFloatProperty(key, floatVal);
                case PropertyType.Enum:
                    if (value != null && property.enumType != null && Enum.IsDefined(property.enumType, value))
                    {
                        return value.ToString();
                    }
                    return property.value_default != null ? property.value_default.ToString() : string.Empty;
                default:
                    return value;
            }
        }

        private static bool TryConvertJsonToProperty(
            ADOFAI.PropertyInfo property,
            string key,
            object rawValue,
            out object convertedValue,
            out string error)
        {
            convertedValue = null;
            error = null;

            switch (property.type)
            {
                case PropertyType.Bool:
                    bool boolVal;
                    if (!TryConvertToBool(rawValue, out boolVal))
                    {
                        error = "expected boolean.";
                        return false;
                    }

                    convertedValue = boolVal;
                    return true;

                case PropertyType.Float:
                    float floatVal;
                    if (!TryConvertToFiniteFloat(rawValue, out floatVal))
                    {
                        error = "expected finite number.";
                        return false;
                    }

                    convertedValue = SanitizeFloatProperty(key, floatVal);
                    return true;

                case PropertyType.Enum:
                    if (property.enumType == null)
                    {
                        error = "enum type is undefined.";
                        return false;
                    }

                    string enumText = rawValue as string;
                    if (enumText != null)
                    {
                        try
                        {
                            object parsedEnum = Enum.Parse(property.enumType, enumText, true);
                            if (Enum.IsDefined(property.enumType, parsedEnum))
                            {
                                convertedValue = parsedEnum;
                                return true;
                            }
                        }
                        catch (ArgumentException)
                        {
                        }

                        error = "unknown enum value '" + enumText + "'.";
                        return false;
                    }

                    int enumInt;
                    if (TryConvertToExactInt(rawValue, out enumInt)
                        && Enum.IsDefined(property.enumType, enumInt))
                    {
                        convertedValue = Enum.ToObject(property.enumType, enumInt);
                        return true;
                    }

                    error = "invalid enum value.";
                    return false;

                default:
                    convertedValue = rawValue;
                    return true;
            }
        }

        private static float SanitizeFloatProperty(string key, float value)
        {
            PlanetGaugeFloatRule rule = PlanetGaugeFloatRules.Find(key);
            return rule != null ? rule.Sanitize(value) : PlanetGaugeValueRules.SanitizeFinite(value, 0f);
        }

        private static bool TryConvertToBool(object value, out bool result)
        {
            if (value is bool)
            {
                result = (bool)value;
                return true;
            }

            string text = value as string;
            if (text != null)
            {
                if (string.Equals(text, "true", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(text, "Enabled", StringComparison.OrdinalIgnoreCase))
                {
                    result = true;
                    return true;
                }

                if (string.Equals(text, "false", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(text, "Disabled", StringComparison.OrdinalIgnoreCase))
                {
                    result = false;
                    return true;
                }
            }

            result = false;
            return false;
        }

        private static bool TryConvertToExactInt(object value, out int result)
        {
            if (value is int)
            {
                result = (int)value;
                return true;
            }

            if (value is long)
            {
                long l = (long)value;
                if (l >= int.MinValue && l <= int.MaxValue)
                {
                    result = (int)l;
                    return true;
                }
            }

            if (value is double)
            {
                double d = (double)value;
                if (!double.IsNaN(d)
                    && !double.IsInfinity(d)
                    && Math.Floor(d) == d
                    && d >= int.MinValue
                    && d <= int.MaxValue)
                {
                    result = (int)d;
                    return true;
                }
            }

            result = 0;
            return false;
        }

        private static bool TryConvertToFiniteFloat(object value, out float result)
        {
            if (value is float)
            {
                float f = (float)value;
                if (!float.IsNaN(f) && !float.IsInfinity(f))
                {
                    result = f;
                    return true;
                }

                result = 0f;
                return false;
            }

            if (value is double)
            {
                double d = (double)value;
                if (!double.IsNaN(d) && !double.IsInfinity(d))
                {
                    float f = (float)d;
                    if (!float.IsNaN(f) && !float.IsInfinity(f))
                    {
                        result = f;
                        return true;
                    }
                }

                result = 0f;
                return false;
            }

            if (value is long)
            {
                result = (long)value;
                return true;
            }

            if (value is int)
            {
                result = (int)value;
                return true;
            }

            if (value is decimal)
            {
                result = (float)(decimal)value;
                return !float.IsNaN(result) && !float.IsInfinity(result);
            }

            result = 0f;
            return false;
        }

        private static string ResolveInitialDirectory(string levelPath)
        {
            if (!string.IsNullOrWhiteSpace(levelPath))
            {
                try
                {
                    string levelDirectory = Path.GetDirectoryName(levelPath);
                    if (!string.IsNullOrWhiteSpace(levelDirectory) && Directory.Exists(levelDirectory))
                    {
                        return levelDirectory;
                    }
                }
                catch (ArgumentException)
                {
                }
            }

            if (!string.IsNullOrWhiteSpace(lastUsedDirectory) && Directory.Exists(lastUsedDirectory))
            {
                return lastUsedDirectory;
            }

            if (!string.IsNullOrWhiteSpace(Main.ModDirectory) && Directory.Exists(Main.ModDirectory))
            {
                return Main.ModDirectory;
            }

            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private static string SanitizeFileName(string name)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder builder = new StringBuilder(name.Length);
            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];
                bool isInvalid = false;
                for (int j = 0; j < invalid.Length; j++)
                {
                    if (ch == invalid[j])
                    {
                        isInvalid = true;
                        break;
                    }
                }

                if (!isInvalid)
                {
                    builder.Append(ch);
                }
            }

            return builder.ToString().Trim();
        }

        private static void SetAvailabilityStatus(MapSettingsAvailabilityReason reason)
        {
            switch (reason)
            {
                case MapSettingsAvailabilityReason.ModDisabled:
                    SetStatus(StatusKind.ModDisabled, false);
                    break;
                case MapSettingsAvailabilityReason.EditorInPlayMode:
                    SetStatus(StatusKind.EditorInPlayMode, false);
                    break;
                case MapSettingsAvailabilityReason.NotInEditor:
                default:
                    SetStatus(StatusKind.NotInEditor, false);
                    break;
            }
        }

        private static void SetImportFailureStatus(
            MapSettingsImportFailureKind failureKind,
            object[] arguments)
        {
            switch (failureKind)
            {
                case MapSettingsImportFailureKind.FileNotFound:
                    SetStatus(StatusKind.ImportFileNotFound, false);
                    break;
                case MapSettingsImportFailureKind.InvalidExtension:
                    SetStatus(StatusKind.ImportInvalidExtension, false);
                    break;
                case MapSettingsImportFailureKind.InvalidVersion:
                    SetStatus(StatusKind.ImportVersionInvalid, false);
                    break;
                case MapSettingsImportFailureKind.VersionTooNew:
                    SetStatus(StatusKind.ImportVersionTooNew, false, arguments);
                    break;
                case MapSettingsImportFailureKind.NoEvents:
                    SetStatus(StatusKind.ImportNoEvents, false);
                    break;
                case MapSettingsImportFailureKind.TileCountInsufficient:
                    SetStatus(StatusKind.ImportTileCountInsufficient, false, arguments);
                    break;
                case MapSettingsImportFailureKind.FileTooLarge:
                    SetStatus(StatusKind.ImportFileTooLarge, false, arguments);
                    break;
                case MapSettingsImportFailureKind.TooManyEvents:
                    SetStatus(StatusKind.ImportTooManyEvents, false, arguments);
                    break;
                case MapSettingsImportFailureKind.InvalidJsonOrSchema:
                default:
                    SetStatus(StatusKind.ImportInvalidFormat, false, arguments);
                    break;
            }
        }

        private static void SetStatus(StatusKind kind, bool mapMismatchWarning, params object[] arguments)
        {
            lastStatusKind = kind;
            lastStatusArguments = SanitizeStatusArguments(arguments);
            lastMapMismatchWarning = mapMismatchWarning;
            lastStatusNotice = TimedNotice.Start(IsTemporaryStatus(kind));
        }

        /// 완료·취소 알림만 자동으로 숨김 / 실패 원인은 계속 표시
        private static bool IsTemporaryStatus(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.ExportSucceeded:
                case StatusKind.ExportNoEvents:
                case StatusKind.ImportSucceeded:
                case StatusKind.ImportVersionInvalid:
                case StatusKind.ImportVersionTooNew:
                case StatusKind.ImportNoEvents:
                case StatusKind.ImportTileCountInsufficient:
                case StatusKind.ImportFileTooLarge:
                case StatusKind.ImportTooManyEvents:
                    return true;
                default:
                    return false;
            }
        }

        private static object[] SanitizeStatusArguments(object[] arguments)
        {
            if (arguments == null || arguments.Length == 0)
            {
                return arguments;
            }

            object[] sanitized = new object[arguments.Length];
            for (int i = 0; i < arguments.Length; i++)
            {
                string text = arguments[i] as string;
                sanitized[i] = text != null
                    ? (object)SanitizeMessageFragment(text, MaxStatusFragmentLength)
                    : arguments[i];
            }

            return sanitized;
        }

        /// GUI 메시지용 정리 / 한 줄로 합치고 Rich-Text 태그 무효화
        internal static string SanitizeMessageFragment(string raw, int maxLength)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            string cleaned = Regex.Replace(raw, @"[\p{Cc}\s]+", " ")
                .Replace('<', '\u2039')
                .Replace('>', '\u203A')
                .Trim();
            return cleaned.Length > maxLength ? cleaned.Substring(0, maxLength) + "..." : cleaned;
        }
        private static string FormatStatusMessage(StatusKind kind, object[] args)
        {
            switch (kind)
            {
                case StatusKind.None:
                    return string.Empty;
                case StatusKind.ModDisabled:
                    return LocalizedStrings.MapSettingsTransferUnsupported;
                case StatusKind.NotInEditor:
                    return LocalizedStrings.MapSettingsTransferEditorOnly;
                case StatusKind.EditorInPlayMode:
                    return LocalizedStrings.MapSettingsTransferPlayModeBlocked;
                case StatusKind.ExportNoEvents:
                    return LocalizedStrings.MapSettingsExportNoEvents;
                case StatusKind.ExportSucceeded:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsExportSucceeded, args ?? new object[0]);
                case StatusKind.ExportFailed:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsExportFailed, args ?? new object[0]);
                case StatusKind.ImportSucceeded:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportSucceeded, args ?? new object[0]);
                case StatusKind.ImportFailed:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportFailed, args ?? new object[0]);
                case StatusKind.ImportFileNotFound:
                    return LocalizedStrings.MapSettingsImportFileNotFound;
                case StatusKind.ImportInvalidExtension:
                    return LocalizedStrings.MapSettingsImportInvalidExtension;
                case StatusKind.ImportInvalidFormat:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportInvalidFormat, args ?? new object[0]);
                case StatusKind.ImportVersionInvalid:
                    return LocalizedStrings.MapSettingsImportVersionInvalid;
                case StatusKind.ImportVersionTooNew:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportVersionTooNew, args ?? new object[0]);
                case StatusKind.ImportNoEvents:
                    return LocalizedStrings.MapSettingsImportNoEvents;
                case StatusKind.ImportTileCountInsufficient:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportTileCountInsufficient, args ?? new object[0]);
                case StatusKind.ImportFileTooLarge:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportFileTooLarge, args ?? new object[0]);
                case StatusKind.ImportTooManyEvents:
                    return LocalizedStrings.Format(LocalizedStrings.MapSettingsImportTooManyEvents, args ?? new object[0]);
                default:
                    return string.Empty;
            }
        }
    }
}
