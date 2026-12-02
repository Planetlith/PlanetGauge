using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityFileDialog;

namespace PlanetGauge
{
    public enum GaugeSkinFillDirection
    {
        Horizontal = 0,
        Vertical = 1
    }

    internal struct GaugeSkinPixelBounds
    {
        internal GaugeSkinPixelBounds(int minX, int minY, int maxX, int maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        internal int MinX { get; }
        internal int MinY { get; }
        internal int MaxX { get; }
        internal int MaxY { get; }
        internal int Width { get { return MaxX - MinX + 1; } }
        internal int Height { get { return MaxY - MinY + 1; } }

        public override string ToString()
        {
            return "X=" + MinX + ".." + MaxX
                + " Y=" + MinY + ".." + MaxY;
        }
    }

    internal struct GaugeSkinRect
    {
        internal GaugeSkinRect(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }

        internal float Left { get; }
        internal float Bottom { get; }
        internal float Right { get; }
        internal float Top { get; }
        internal float Width { get { return Right - Left; } }
        internal float Height { get { return Top - Bottom; } }
        internal Vector2 Center { get { return new Vector2((Left + Right) * 0.5f, (Bottom + Top) * 0.5f); } }

        internal static GaugeSkinRect Union(GaugeSkinRect left, GaugeSkinRect right)
        {
            return new GaugeSkinRect(
                Mathf.Min(left.Left, right.Left),
                Mathf.Min(left.Bottom, right.Bottom),
                Mathf.Max(left.Right, right.Right),
                Mathf.Max(left.Top, right.Top));
        }

        internal GaugeSkinRect Offset(Vector2 offset)
        {
            return new GaugeSkinRect(
                Left + offset.x,
                Bottom + offset.y,
                Right + offset.x,
                Top + offset.y);
        }
    }

    internal sealed class GaugeSkinTexture : IDisposable
    {
        private Color32[][] animationFrames;
        private readonly float[] animationFrameDurations;
        private readonly float animationStartedAt;
        private readonly float animationDuration;
        private int currentAnimationFrame;

        internal GaugeSkinTexture(
            Texture2D texture,
            GaugeSkinPixelBounds alphaBounds,
            string sourcePath,
            long sourceBytes,
            Color32[][] frames = null,
            float[] frameDurations = null)
        {
            Texture = texture;
            AlphaBounds = alphaBounds;
            SourcePath = sourcePath;
            SourceBytes = sourceBytes;
            animationFrames = frames;
            animationFrameDurations = frameDurations;
            animationStartedAt = Time.unscaledTime;
            if (frames != null && frameDurations != null && frames.Length > 1)
            {
                float duration = 0f;
                for (int i = 0; i < frames.Length && i < frameDurations.Length; i++)
                {
                    duration += Mathf.Max(0.01f, frameDurations[i]);
                }
                animationDuration = duration;
            }
        }

        internal Texture2D Texture { get; private set; }
        internal GaugeSkinPixelBounds AlphaBounds { get; }
        internal string SourcePath { get; }
        internal long SourceBytes { get; }
        internal int Width { get { return Texture == null ? 0 : Texture.width; } }
        internal int Height { get { return Texture == null ? 0 : Texture.height; } }

        internal GaugeSkinRect GetCenteredAlphaRect(Vector2 offset)
        {
            return new GaugeSkinRect(
                AlphaBounds.MinX - Width * 0.5f + offset.x,
                AlphaBounds.MinY - Height * 0.5f + offset.y,
                AlphaBounds.MaxX + 1f - Width * 0.5f + offset.x,
                AlphaBounds.MaxY + 1f - Height * 0.5f + offset.y);
        }

        internal void UpdateAnimation(float time)
        {
            if (Texture == null
                || animationFrames == null
                || animationFrames.Length < 2
                || animationFrameDurations == null
                || animationDuration <= 0f)
            {
                return;
            }

            double elapsed = Math.Max(0d, (double)time - animationStartedAt);
            double position = elapsed % animationDuration;
            int nextFrame = 0;
            while (nextFrame < animationFrames.Length - 1)
            {
                float duration = nextFrame < animationFrameDurations.Length
                    ? Mathf.Max(0.01f, animationFrameDurations[nextFrame])
                    : 0.1f;
                if (position < duration)
                {
                    break;
                }

                position -= duration;
                nextFrame++;
            }

            if (nextFrame == currentAnimationFrame)
            {
                return;
            }

            Texture.SetPixels32(animationFrames[nextFrame]);
            Texture.Apply(false, false);
            currentAnimationFrame = nextFrame;
        }

        public void Dispose()
        {
            if (Texture != null)
            {
                UnityEngine.Object.Destroy(Texture);
                Texture = null;
            }
            animationFrames = null;
        }
    }

    internal sealed class GaugeSkinAsset : IDisposable
    {
        internal GaugeSkinAsset(
            GaugeSkinTexture health,
            GaugeSkinTexture frame,
            GaugeSkinFillDirection direction)
        {
            Health = health;
            Frame = frame;
            Direction = direction;
            HealthRect = health.GetCenteredAlphaRect(Vector2.zero);
            FrameRect = frame == null
                ? default(GaugeSkinRect)
                : frame.GetCenteredAlphaRect(Vector2.zero);
            ContentRect = frame == null
                ? HealthRect
                : GaugeSkinRect.Union(HealthRect, FrameRect);
        }

        internal GaugeSkinTexture Health { get; }
        internal GaugeSkinTexture Frame { get; }
        internal GaugeSkinFillDirection Direction { get; }
        internal GaugeSkinRect HealthRect { get; }
        internal GaugeSkinRect FrameRect { get; }
        internal GaugeSkinRect ContentRect { get; }

        public void Dispose()
        {
            Health.Dispose();
            if (Frame != null)
            {
                Frame.Dispose();
            }
        }
    }

    internal static class GaugeSkinManager
    {
        private enum MessageKind
        {
            None,
            FileSelectionFailed,
            SelectHealthImageFirst,
            SkinLoadsWhenEnabled,
            CustomSkinApplied,
            SkinApplyFailed,
            UsingDefaultSkin
        }

        private const long LargeFileBytes = 32L * 1024L * 1024L;
        private const int LargeDimension = 4096;
        private const long LargeDecodedBytes = 64L * 1024L * 1024L;

        private enum ImageFormat
        {
            Png,
            Jpeg,
            Gif
        }

        private static MethodInfo loadImageMethod;
        private static GaugeSkinAsset current;
        private static int revision;
        private static MessageKind lastMessageKind;
        private static string lastMessageArgument;

        internal static GaugeSkinAsset Current { get { return current; } }
        internal static int Revision { get { return revision; } }
        internal static string LastMessage { get { return GetLastMessage(); } }
        internal static string LastWarning { get; private set; }

        internal static void OnLanguageChanged()
        {
            // 경고는 여러 이미지의 측정값을 합친 일회성 문자열이므로 이전 언어 문구를 남기지 않는다.
            LastWarning = null;
        }

        internal static string PickImage(string currentPath, string title)
        {
            try
            {
                string directory = Main.ModDirectory;
                if (!string.IsNullOrWhiteSpace(currentPath))
                {
                    string candidate = Path.GetDirectoryName(currentPath);
                    if (!string.IsNullOrWhiteSpace(candidate) && Directory.Exists(candidate))
                    {
                        directory = candidate;
                    }
                }

                string selected = FileBrowser.PickFile(
                    directory,
                    LocalizedStrings.SupportedGaugeImages,
                    new[] { "png", "jpg", "jpeg", "gif" },
                    title);
                return string.IsNullOrWhiteSpace(selected)
                    ? currentPath
                    : Path.GetFullPath(selected);
            }
            catch (Exception exception)
            {
                SetLastMessage(MessageKind.FileSelectionFailed, exception.Message);
                Main.LogException("게이지 스킨 이미지 파일 선택에 실패했습니다.", exception);
                return currentPath;
            }
        }

        internal static bool TryApply(PlanetGaugeSettings settings, bool logFailure)
        {
            if (settings == null || string.IsNullOrWhiteSpace(settings.HealthSkinImagePath))
            {
                SetLastMessage(MessageKind.SelectHealthImageFirst);
                LastWarning = null;
                return false;
            }
            if (!Main.IsEnabled)
            {
                settings.CustomGaugeSkinEnabled = true;
                SetLastMessage(MessageKind.SkinLoadsWhenEnabled);
                LastWarning = null;
                return true;
            }

            GaugeSkinTexture health = null;
            GaugeSkinTexture frame = null;
            try
            {
                List<string> warnings = new List<string>();
                health = LoadTexture(
                    settings.HealthSkinImagePath,
                    LocalizedStrings.HealthImageAsset,
                    warnings);
                if (!string.IsNullOrWhiteSpace(settings.FrameSkinImagePath))
                {
                    frame = LoadTexture(
                        settings.FrameSkinImagePath,
                        LocalizedStrings.FrameImageAsset,
                        warnings);
                }

                GaugeSkinAsset next = new GaugeSkinAsset(
                    health,
                    frame,
                    settings.SkinFillDirection);
                health = null;
                frame = null;

                GaugeSkinAsset previous = current;
                current = next;
                revision++;
                settings.CustomGaugeSkinEnabled = true;
                SetLastMessage(MessageKind.CustomSkinApplied);
                LastWarning = warnings.Count == 0 ? null : string.Join("\n", warnings.ToArray());
                if (previous != null)
                {
                    previous.Dispose();
                }

                return true;
            }
            catch (Exception exception)
            {
                if (health != null)
                {
                    health.Dispose();
                }
                if (frame != null)
                {
                    frame.Dispose();
                }

                SetLastMessage(MessageKind.SkinApplyFailed, exception.Message);
                LastWarning = null;
                if (logFailure)
                {
                    Main.LogException("커스텀 게이지 스킨을 적용하지 못했습니다.", exception);
                }
                return false;
            }
        }

        internal static void LoadEnabledSettings(PlanetGaugeSettings settings)
        {
            if (settings != null && settings.CustomGaugeSkinEnabled)
            {
                TryApply(settings, true);
            }
        }

        internal static void ResetToDefault(PlanetGaugeSettings settings)
        {
            GaugeSkinAsset previous = current;
            current = null;
            revision++;
            if (settings != null)
            {
                settings.CustomGaugeSkinEnabled = false;
            }
            SetLastMessage(MessageKind.UsingDefaultSkin);
            LastWarning = null;
            if (previous != null)
            {
                previous.Dispose();
            }
        }

        internal static void Dispose()
        {
            GaugeSkinAsset previous = current;
            current = null;
            revision++;
            if (previous != null)
            {
                previous.Dispose();
            }
        }

        internal static string DescribeCurrent()
        {
            GaugeSkinAsset skin = current;
            if (skin == null)
            {
                return LocalizedStrings.DefaultSkinDescription;
            }

            string frameDescription = skin.Frame == null
                ? LocalizedStrings.NoFrameDescription
                : LocalizedStrings.Format(
                    LocalizedStrings.FrameDescription,
                    skin.Frame.Width,
                    skin.Frame.Height,
                    skin.Frame.AlphaBounds);
            return LocalizedStrings.Format(
                LocalizedStrings.CustomSkinDescription,
                skin.Direction,
                skin.Health.Width,
                skin.Health.Height,
                skin.Health.AlphaBounds,
                frameDescription);
        }

        private static void SetLastMessage(MessageKind kind, string argument = null)
        {
            lastMessageKind = kind;
            lastMessageArgument = argument;
        }

        private static string GetLastMessage()
        {
            switch (lastMessageKind)
            {
                case MessageKind.FileSelectionFailed:
                    return LocalizedStrings.Format(
                        LocalizedStrings.FileSelectionFailed,
                        lastMessageArgument);
                case MessageKind.SelectHealthImageFirst:
                    return LocalizedStrings.SelectHealthImageFirst;
                case MessageKind.SkinLoadsWhenEnabled:
                    return LocalizedStrings.SkinLoadsWhenEnabled;
                case MessageKind.CustomSkinApplied:
                    return LocalizedStrings.CustomSkinApplied;
                case MessageKind.SkinApplyFailed:
                    return LocalizedStrings.Format(
                        LocalizedStrings.SkinApplyFailed,
                        lastMessageArgument);
                case MessageKind.UsingDefaultSkin:
                    return LocalizedStrings.UsingDefaultSkin;
                default:
                    return null;
            }
        }

        private static GaugeSkinTexture LoadTexture(
            string path,
            string label,
            List<string> warnings)
        {
            string fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException(
                    LocalizedStrings.Format(LocalizedStrings.FileNotFound, label),
                    fullPath);
            }

            ImageFormat format = GetImageFormat(fullPath, label);

            byte[] bytes = File.ReadAllBytes(fullPath);
            int headerWidth;
            int headerHeight;
            ReadImageHeader(format, bytes, out headerWidth, out headerHeight);

            if (format == ImageFormat.Gif)
            {
                GaugeSkinGifFrames gif = GaugeSkinGifDecoder.Decode(bytes);
                if (gif.Width != headerWidth || gif.Height != headerHeight)
                {
                    throw new InvalidDataException(LocalizedStrings.GifHeaderInvalid);
                }

                long decodedBytes = EstimateDecodedBytes(headerWidth, headerHeight, gif.Frames.Length);
                AddLargeImageWarning(
                    warnings,
                    label,
                    headerWidth,
                    headerHeight,
                    bytes.LongLength,
                    decodedBytes);

                Texture2D gifTexture = null;
                try
                {
                    gifTexture = CreateTexture(label, headerWidth, headerHeight);
                    gifTexture.SetPixels32(gif.Frames[0]);
                    gifTexture.wrapMode = TextureWrapMode.Clamp;
                    gifTexture.filterMode = FilterMode.Bilinear;

                    GaugeSkinPixelBounds gifBounds = FindAlphaBounds(
                        gif.Frames,
                        headerWidth,
                        headerHeight,
                        label);
                    Color32[][] animationFrames = gif.Frames.Length > 1
                        ? gif.Frames
                        : null;
                    gifTexture.Apply(false, animationFrames == null);
                    GaugeSkinTexture result = new GaugeSkinTexture(
                        gifTexture,
                        gifBounds,
                        fullPath,
                        bytes.LongLength,
                        animationFrames,
                        animationFrames == null ? null : gif.FrameDurations);
                    gifTexture = null;
                    return result;
                }
                finally
                {
                    if (gifTexture != null)
                    {
                        UnityEngine.Object.Destroy(gifTexture);
                    }
                }
            }

            long staticDecodedBytes = EstimateDecodedBytes(headerWidth, headerHeight, 1);
            AddLargeImageWarning(
                warnings,
                label,
                headerWidth,
                headerHeight,
                bytes.LongLength,
                staticDecodedBytes);

            Texture2D texture = null;
            try
            {
                texture = CreateTexture(label, headerWidth, headerHeight);
                if (!LoadUnityImage(texture, bytes))
                {
                    throw new InvalidDataException(LocalizedStrings.Format(
                        LocalizedStrings.TextureConversionFailed,
                        label));
                }
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Bilinear;

                Color32[] pixels = texture.GetPixels32();
                GaugeSkinPixelBounds bounds = FindAlphaBounds(
                    pixels,
                    texture.width,
                    texture.height,
                    label);
                texture.Apply(false, true);
                GaugeSkinTexture result = new GaugeSkinTexture(
                    texture,
                    bounds,
                    fullPath,
                    bytes.LongLength);
                texture = null;
                return result;
            }
            finally
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }
        }

        private static Texture2D CreateTexture(string label, int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "PlanetGauge.Skin." + label;
            return texture;
        }

        private static void AddLargeImageWarning(
            List<string> warnings,
            string label,
            int width,
            int height,
            long sourceBytes,
            long decodedBytes)
        {
            if (width > LargeDimension
                || height > LargeDimension
                || sourceBytes > LargeFileBytes
                || decodedBytes > LargeDecodedBytes)
            {
                warnings.Add(LocalizedStrings.Format(
                    LocalizedStrings.ImageVeryLarge,
                    label,
                    width,
                    height,
                    FormatMiB(sourceBytes),
                    FormatMiB(decodedBytes)));
            }
        }

        private static long EstimateDecodedBytes(int width, int height, int frameCount)
        {
            long pixels = (long)width * height;
            if (pixels <= 0 || frameCount <= 0 || pixels > long.MaxValue / 4L / frameCount)
            {
                return long.MaxValue;
            }

            return pixels * 4L * frameCount;
        }

        private static GaugeSkinPixelBounds FindAlphaBounds(
            Color32[] pixels,
            int width,
            int height,
            string label)
        {
            int minX = width;
            int minY = height;
            int maxX = -1;
            int maxY = -1;
            for (int y = 0; y < height; y++)
            {
                int row = y * width;
                for (int x = 0; x < width; x++)
                {
                    if (pixels[row + x].a == 0)
                    {
                        continue;
                    }

                    minX = Mathf.Min(minX, x);
                    minY = Mathf.Min(minY, y);
                    maxX = Mathf.Max(maxX, x);
                    maxY = Mathf.Max(maxY, y);
                }
            }

            if (maxX < minX || maxY < minY)
            {
                throw new InvalidDataException(LocalizedStrings.Format(
                    LocalizedStrings.ImageFullyTransparent,
                    label));
            }

            return new GaugeSkinPixelBounds(minX, minY, maxX, maxY);
        }

        private static GaugeSkinPixelBounds FindAlphaBounds(
            Color32[][] frames,
            int width,
            int height,
            string label)
        {
            int minX = width;
            int minY = height;
            int maxX = -1;
            int maxY = -1;
            for (int frameIndex = 0; frameIndex < frames.Length; frameIndex++)
            {
                Color32[] pixels = frames[frameIndex];
                for (int y = 0; y < height; y++)
                {
                    int row = y * width;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[row + x].a == 0)
                        {
                            continue;
                        }

                        minX = Mathf.Min(minX, x);
                        minY = Mathf.Min(minY, y);
                        maxX = Mathf.Max(maxX, x);
                        maxY = Mathf.Max(maxY, y);
                    }
                }
            }

            if (maxX < minX || maxY < minY)
            {
                throw new InvalidDataException(LocalizedStrings.Format(
                    LocalizedStrings.ImageFullyTransparent,
                    label));
            }

            return new GaugeSkinPixelBounds(minX, minY, maxX, maxY);
        }

        internal static bool LoadPng(Texture2D texture, byte[] bytes)
        {
            return LoadUnityImage(texture, bytes);
        }

        private static bool LoadUnityImage(Texture2D texture, byte[] bytes)
        {
            if (loadImageMethod == null)
            {
                Type imageConversionType = Type.GetType(
                    "UnityEngine.ImageConversion, UnityEngine.ImageConversionModule",
                    false);
                loadImageMethod = imageConversionType == null
                    ? null
                    : imageConversionType.GetMethod(
                        "LoadImage",
                        BindingFlags.Public | BindingFlags.Static,
                        null,
                        new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) },
                        null);
            }
            if (loadImageMethod == null || loadImageMethod.ReturnType != typeof(bool))
            {
                throw new MissingMethodException(
                    LocalizedStrings.LoadImageMethodMissing);
            }

            return (bool)loadImageMethod.Invoke(null, new object[] { texture, bytes, false });
        }

        private static ImageFormat GetImageFormat(string path, string label)
        {
            string extension = Path.GetExtension(path);
            if (string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase))
            {
                return ImageFormat.Png;
            }
            if (string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                return ImageFormat.Jpeg;
            }
            if (string.Equals(extension, ".gif", StringComparison.OrdinalIgnoreCase))
            {
                return ImageFormat.Gif;
            }

            throw new InvalidDataException(
                LocalizedStrings.Format(LocalizedStrings.FileMustBeSupportedImage, label));
        }

        private static void ReadImageHeader(
            ImageFormat format,
            byte[] bytes,
            out int width,
            out int height)
        {
            switch (format)
            {
                case ImageFormat.Png:
                    ReadPngHeader(bytes, out width, out height);
                    return;
                case ImageFormat.Jpeg:
                    ReadJpegHeader(bytes, out width, out height);
                    return;
                case ImageFormat.Gif:
                    ReadGifHeader(bytes, out width, out height);
                    return;
                default:
                    throw new InvalidDataException(LocalizedStrings.ImageHeaderInvalid);
            }
        }

        private static void ReadPngHeader(byte[] bytes, out int width, out int height)
        {
            byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (bytes == null || bytes.Length < 24)
            {
                throw new InvalidDataException(LocalizedStrings.ImageHeaderTooShort);
            }
            for (int index = 0; index < signature.Length; index++)
            {
                if (bytes[index] != signature[index])
                {
                    throw new InvalidDataException(LocalizedStrings.ImageHeaderInvalid);
                }
            }
            if (bytes[12] != (byte)'I'
                || bytes[13] != (byte)'H'
                || bytes[14] != (byte)'D'
                || bytes[15] != (byte)'R')
            {
                throw new InvalidDataException(LocalizedStrings.ImageHeaderInvalid);
            }

            uint rawWidth = ReadUInt32BigEndian(bytes, 16);
            uint rawHeight = ReadUInt32BigEndian(bytes, 20);
            if (rawWidth == 0 || rawHeight == 0 || rawWidth > int.MaxValue || rawHeight > int.MaxValue)
            {
                throw new InvalidDataException(LocalizedStrings.ImageDimensionsInvalid);
            }
            width = (int)rawWidth;
            height = (int)rawHeight;
        }

        private static void ReadGifHeader(byte[] bytes, out int width, out int height)
        {
            if (!GaugeSkinGifDecoder.HasGifSignature(bytes) || bytes.Length < 10)
            {
                throw new InvalidDataException(LocalizedStrings.GifHeaderInvalid);
            }

            width = bytes[6] | (bytes[7] << 8);
            height = bytes[8] | (bytes[9] << 8);
            if (width <= 0 || height <= 0)
            {
                throw new InvalidDataException(LocalizedStrings.ImageDimensionsInvalid);
            }
        }

        private static void ReadJpegHeader(byte[] bytes, out int width, out int height)
        {
            width = 0;
            height = 0;
            if (bytes == null || bytes.Length < 4
                || bytes[0] != 0xff || bytes[1] != 0xd8)
            {
                throw new InvalidDataException(LocalizedStrings.ImageHeaderInvalid);
            }

            int offset = 2;
            while (offset < bytes.Length)
            {
                while (offset < bytes.Length && bytes[offset] == 0xff)
                {
                    offset++;
                }
                if (offset >= bytes.Length)
                {
                    break;
                }

                byte marker = bytes[offset++];
                if (marker == 0xd9 || marker == 0xda)
                {
                    break;
                }
                if (marker == 0x01 || (marker >= 0xd0 && marker <= 0xd8))
                {
                    continue;
                }
                if (offset + 2 > bytes.Length)
                {
                    break;
                }

                int segmentLength = ReadUInt16BigEndian(bytes, offset);
                if (segmentLength < 2 || offset + segmentLength > bytes.Length)
                {
                    break;
                }

                if (IsJpegStartOfFrame(marker))
                {
                    if (segmentLength < 7)
                    {
                        break;
                    }
                    height = ReadUInt16BigEndian(bytes, offset + 3);
                    width = ReadUInt16BigEndian(bytes, offset + 5);
                    if (width <= 0 || height <= 0)
                    {
                        throw new InvalidDataException(LocalizedStrings.ImageDimensionsInvalid);
                    }
                    return;
                }

                offset += segmentLength;
            }

            throw new InvalidDataException(LocalizedStrings.ImageHeaderInvalid);
        }

        private static bool IsJpegStartOfFrame(byte marker)
        {
            switch (marker)
            {
                case 0xc0:
                case 0xc1:
                case 0xc2:
                case 0xc3:
                case 0xc5:
                case 0xc6:
                case 0xc7:
                case 0xc9:
                case 0xca:
                case 0xcb:
                case 0xcd:
                case 0xce:
                case 0xcf:
                    return true;
                default:
                    return false;
            }
        }

        private static int ReadUInt16BigEndian(byte[] bytes, int offset)
        {
            return (bytes[offset] << 8) | bytes[offset + 1];
        }

        private static uint ReadUInt32BigEndian(byte[] bytes, int offset)
        {
            return ((uint)bytes[offset] << 24)
                | ((uint)bytes[offset + 1] << 16)
                | ((uint)bytes[offset + 2] << 8)
                | bytes[offset + 3];
        }

        private static string FormatMiB(long bytes)
        {
            return (bytes / (1024d * 1024d)).ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
