using System;
using System.Collections.Generic;
using DrawingBitmap = System.Drawing.Bitmap;
using DrawingColor = System.Drawing.Color;
using DrawingGraphics = System.Drawing.Graphics;
using DrawingImage = System.Drawing.Image;
using DrawingRectangle = System.Drawing.Rectangle;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PlanetGauge
{
    internal sealed class GaugeSkinGifFrames
    {
        internal GaugeSkinGifFrames(int width, int height, Color32[][] frames, float[] frameDurations)
        {
            Width = width;
            Height = height;
            Frames = frames;
            FrameDurations = frameDurations;
        }

        internal int Width { get; }
        internal int Height { get; }
        internal Color32[][] Frames { get; }
        internal float[] FrameDurations { get; }
    }

    internal static class GaugeSkinGifDecoder
    {
        private const int MaximumFrameCount = 600;
        private const long MaximumDecodedFrameBytes = 64L * 1024L * 1024L;
        private const int FrameDelayPropertyId = 0x5100;

        internal static GaugeSkinGifFrames Decode(byte[] bytes)
        {
            if (!HasGifSignature(bytes))
            {
                throw new InvalidDataException(LocalizedStrings.GifHeaderInvalid);
            }

            using (MemoryStream stream = new MemoryStream(bytes, false))
            using (DrawingImage image = DrawingImage.FromStream(stream, true, true))
            {
                int width = image.Width;
                int height = image.Height;
                if (width <= 0 || height <= 0)
                {
                    throw new InvalidDataException(LocalizedStrings.ImageDimensionsInvalid);
                }

                FrameDimension timeDimension = FrameDimension.Time;
                int frameCount = image.GetFrameCount(timeDimension);
                if (frameCount <= 0 || frameCount > MaximumFrameCount)
                {
                    throw new InvalidDataException(LocalizedStrings.GifFrameCountInvalid);
                }

                long pixelCount = (long)width * height;
                if (pixelCount <= 0
                    || pixelCount > int.MaxValue
                    || pixelCount > MaximumDecodedFrameBytes / 4L / frameCount)
                {
                    throw new InvalidDataException(LocalizedStrings.GifAnimationTooLarge);
                }

                float[] frameDurations = ReadFrameDurations(image, frameCount);
                List<Color32[]> frames = new List<Color32[]>(frameCount);
                for (int frameIndex = 0; frameIndex < frameCount; frameIndex++)
                {
                    image.SelectActiveFrame(timeDimension, frameIndex);
                    using (DrawingBitmap frame = new DrawingBitmap(width, height, PixelFormat.Format32bppArgb))
                    using (DrawingGraphics graphics = DrawingGraphics.FromImage(frame))
                    {
                        graphics.Clear(DrawingColor.Transparent);
                        graphics.CompositingMode = CompositingMode.SourceOver;
                        graphics.DrawImage(image, new DrawingRectangle(0, 0, width, height));
                        frames.Add(ReadPixels(frame));
                    }
                }

                return new GaugeSkinGifFrames(
                    width,
                    height,
                    frames.ToArray(),
                    frameDurations);
            }
        }

        internal static bool HasGifSignature(byte[] bytes)
        {
            return bytes != null
                && bytes.Length >= 6
                && bytes[0] == (byte)'G'
                && bytes[1] == (byte)'I'
                && bytes[2] == (byte)'F'
                && bytes[3] == (byte)'8'
                && (bytes[4] == (byte)'7' || bytes[4] == (byte)'9')
                && bytes[5] == (byte)'a';
        }

        private static float[] ReadFrameDurations(DrawingImage image, int frameCount)
        {
            float[] durations = new float[frameCount];
            for (int i = 0; i < durations.Length; i++)
            {
                durations[i] = 0.1f;
            }

            try
            {
                PropertyItem property = image.GetPropertyItem(FrameDelayPropertyId);
                byte[] values = property == null ? null : property.Value;
                if (values == null || values.Length < 4)
                {
                    return durations;
                }

                int availableFrames = Math.Min(frameCount, values.Length / 4);
                for (int i = 0; i < availableFrames; i++)
                {
                    int offset = i * 4;
                    uint hundredths = (uint)values[offset]
                        | ((uint)values[offset + 1] << 8)
                        | ((uint)values[offset + 2] << 16)
                        | ((uint)values[offset + 3] << 24);
                    durations[i] = hundredths == 0
                        ? 0.1f
                        : Math.Max(0.01f, hundredths / 100f);
                }
            }
            catch (ArgumentException)
            {
                // 일부 단일 프레임 GIF에는 프레임 시간 메타데이터가 없다.
            }
            catch (ExternalException)
            {
                // 메타데이터를 읽지 못하면 프레임마다 기본 0.1초를 사용한다.
            }

            return durations;
        }

        private static Color32[] ReadPixels(DrawingBitmap bitmap)
        {
            int width = bitmap.Width;
            int height = bitmap.Height;
            DrawingRectangle rectangle = new DrawingRectangle(0, 0, width, height);
            BitmapData data = bitmap.LockBits(
                rectangle,
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int rowLength = Math.Abs(stride);
                if (rowLength < width * 4)
                {
                    throw new InvalidDataException(LocalizedStrings.GifPixelsInvalid);
                }

                byte[] row = new byte[rowLength];
                Color32[] pixels = new Color32[width * height];
                for (int sourceY = 0; sourceY < height; sourceY++)
                {
                    IntPtr rowPointer = new IntPtr(data.Scan0.ToInt64() + (long)sourceY * stride);
                    Marshal.Copy(rowPointer, row, 0, rowLength);
                    int destinationRow = (height - sourceY - 1) * width;
                    for (int x = 0; x < width; x++)
                    {
                        int pixelOffset = x * 4;
                        pixels[destinationRow + x] = new Color32(
                            row[pixelOffset + 2],
                            row[pixelOffset + 1],
                            row[pixelOffset],
                            row[pixelOffset + 3]);
                    }
                }

                return pixels;
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
    }
}
