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

        /// 이미지 중심을 원점으로 한 알파 경계
        internal GaugeSkinRect GetCenteredRect(int imageWidth, int imageHeight)
        {
            return new GaugeSkinRect(
                MinX - imageWidth * 0.5f,
                MinY - imageHeight * 0.5f,
                MaxX + 1f - imageWidth * 0.5f,
                MaxY + 1f - imageHeight * 0.5f);
        }

        public override string ToString()
        {
            return "X=" + MinX + ".." + MaxX
                + " Y=" + MinY + ".." + MaxY;
        }

        internal static bool TryFind(Color32[][] frames, int width, int height, out GaugeSkinPixelBounds bounds)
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

                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }

            bounds = new GaugeSkinPixelBounds(minX, minY, maxX, maxY);
            return maxX >= minX && maxY >= minY;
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
            animationStartedAt = GaugeClock.Time;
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
            return AlphaBounds.GetCenteredRect(Width, Height).Offset(offset);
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

    /// 텍스처로 만들기 전의 정지 이미지 한 장
    internal sealed class GaugeSkinStill
    {
        internal GaugeSkinStill(Color32[] pixels, int width, int height, GaugeSkinPixelBounds bounds)
        {
            Pixels = pixels;
            Width = width;
            Height = height;
            Bounds = bounds;
        }

        internal Color32[] Pixels { get; }
        internal int Width { get; }
        internal int Height { get; }
        internal GaugeSkinPixelBounds Bounds { get; }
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
            CustomSkinApplied,
            SkinApplyFailed,
            UsingDefaultSkin
        }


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
        private static TimedNotice lastMessageNotice;

        internal static GaugeSkinAsset Current { get { return current; } }
        internal static int Revision { get { return revision; } }
        internal static string LastMessage { get { return GetLastMessage(); } }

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

        /// 성공했을 때만 selection을 설정에 저장
        internal static bool TryApply(
            PlanetGaugeSettings settings,
            GaugeSkinSelection selection,
            bool logFailure)
        {
            if (string.IsNullOrWhiteSpace(selection.HealthPath))
            {
                // 적용돼 있던 체력 이미지를 제거한 경우 일반 스킨으로 복귀
                bool removed = !string.IsNullOrWhiteSpace(settings.HealthSkinImagePath);
                selection.CopyTo(settings);
                if (removed)
                {
                    ResetToDefault(settings);
                    return true;
                }

                SetLastMessage(MessageKind.SelectHealthImageFirst);
                return false;
            }
            if (!Main.IsEnabled)
            {
                selection.CopyTo(settings);
                settings.CustomGaugeSkinEnabled = true;
                return true;
            }

            GaugeSkinTexture health = null;
            GaugeSkinTexture frame = null;
            try
            {
                health = LoadTexture(selection.HealthPath, LocalizedStrings.HealthImageAsset);
                if (!string.IsNullOrWhiteSpace(selection.FramePath))
                {
                    frame = LoadTexture(selection.FramePath, LocalizedStrings.FrameImageAsset);
                }

                GaugeSkinAsset next = new GaugeSkinAsset(
                    health,
                    frame,
                    selection.Direction);
                health = null;
                frame = null;

                GaugeSkinAsset previous = current;
                current = next;
                revision++;
                selection.CopyTo(settings);
                settings.CustomGaugeSkinEnabled = true;
                SetLastMessage(MessageKind.CustomSkinApplied);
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
                TryApply(settings, GaugeSkinSelection.From(settings), true);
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
            lastMessageNotice = TimedNotice.Start(
                kind == MessageKind.CustomSkinApplied || kind == MessageKind.UsingDefaultSkin);
        }

        private static string GetLastMessage()
        {
            if (lastMessageNotice.IsExpired())
            {
                return null;
            }

            switch (lastMessageKind)
            {
                case MessageKind.FileSelectionFailed:
                    return LocalizedStrings.Format(
                        LocalizedStrings.FileSelectionFailed,
                        lastMessageArgument);
                case MessageKind.SelectHealthImageFirst:
                    return LocalizedStrings.SelectHealthImageFirst;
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

        /// 미리보기용 로드 / GIF는 전체 프레임의 경계를 쓰되 화면은 첫 프레임만
        internal static GaugeSkinStill LoadStill(string path, string label)
        {
            string fullPath;
            ImageFormat format;
            byte[] bytes = ReadImageFile(path, label, out fullPath, out format);
            if (format == ImageFormat.Gif)
            {
                GaugeSkinGifFrames gif = GaugeSkinGifDecoder.Decode(bytes);
                return new GaugeSkinStill(
                    FindFirstVisibleFrame(gif),
                    gif.Width,
                    gif.Height,
                    FindAlphaBounds(gif.Frames, gif.Width, gif.Height, label));
            }

            Texture2D texture = CreateTexture(label, 2, 2);
            try
            {
                if (!LoadUnityImage(texture, bytes))
                {
                    throw new InvalidDataException(LocalizedStrings.Format(
                        LocalizedStrings.TextureConversionFailed,
                        label));
                }

                Color32[] pixels = texture.GetPixels32();
                return new GaugeSkinStill(
                    pixels,
                    texture.width,
                    texture.height,
                    FindAlphaBounds(pixels, texture.width, texture.height, label));
            }
            finally
            {
                UnityEngine.Object.Destroy(texture);
            }
        }

        /// 투명하게 시작하는 GIF가 빈 화면으로 보이지 않게 건너뜀
        internal static Color32[] FindFirstVisibleFrame(GaugeSkinGifFrames gif)
        {
            foreach (Color32[] pixels in gif.Frames)
            {
                GaugeSkinPixelBounds bounds;
                if (GaugeSkinPixelBounds.TryFind(new[] { pixels }, gif.Width, gif.Height, out bounds))
                {
                    return pixels;
                }
            }

            return gif.Frames[0];
        }

        private static byte[] ReadImageFile(
            string path,
            string label,
            out string fullPath,
            out ImageFormat format)
        {
            fullPath = Path.GetFullPath(path);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException(
                    LocalizedStrings.Format(LocalizedStrings.FileNotFound, label),
                    fullPath);
            }

            format = GetImageFormat(fullPath, label);
            return File.ReadAllBytes(fullPath);
        }

        private static GaugeSkinTexture LoadTexture(string path, string label)
        {
            string fullPath;
            ImageFormat format;
            byte[] bytes = ReadImageFile(path, label, out fullPath, out format);
            if (format == ImageFormat.Gif)
            {
                GaugeSkinGifFrames gif = GaugeSkinGifDecoder.Decode(bytes);
                Texture2D gifTexture = null;
                try
                {
                    gifTexture = CreateTexture(label, gif.Width, gif.Height);
                    gifTexture.SetPixels32(gif.Frames[0]);
                    gifTexture.wrapMode = TextureWrapMode.Clamp;
                    gifTexture.filterMode = FilterMode.Bilinear;

                    GaugeSkinPixelBounds gifBounds = FindAlphaBounds(
                        gif.Frames,
                        gif.Width,
                        gif.Height,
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

            Texture2D texture = null;
            try
            {
                // 헤더가 확장자와 다르면 LoadImage에서 실패
                texture = CreateTexture(label, 2, 2);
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

        private static GaugeSkinPixelBounds FindAlphaBounds(
            Color32[] pixels,
            int width,
            int height,
            string label)
        {
            return FindAlphaBounds(new[] { pixels }, width, height, label);
        }

        private static GaugeSkinPixelBounds FindAlphaBounds(
            Color32[][] frames,
            int width,
            int height,
            string label)
        {
            GaugeSkinPixelBounds bounds;
            if (!GaugeSkinPixelBounds.TryFind(frames, width, height, out bounds))
            {
                throw new InvalidDataException(LocalizedStrings.Format(
                    LocalizedStrings.ImageFullyTransparent,
                    label));
            }

            return bounds;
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
    }
}
