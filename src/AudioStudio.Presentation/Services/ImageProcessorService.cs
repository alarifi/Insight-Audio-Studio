using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AudioStudio.Core.Models;

namespace AudioStudio.Presentation.Services
{
    public class ImageProcessorService
    {
        public async Task<BitmapSource> LoadImageAsync(string path)
        {
            return await Task.Run(() =>
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(path, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                return (BitmapSource)bitmap;
            });
        }

        public async Task<BitmapSource> ProcessAsync(BitmapSource source, CoverArtEditOptions options)
        {
            return await Task.Run(() =>
            {
                BitmapSource current = EnsureBgra32(source);

                if (options.CropToSquare)
                {
                    current = CropCenterSquare(current);
                }

                int targetWidth;
                int targetHeight;
                GetTargetSize(current, options, out targetWidth, out targetHeight);
                if (targetWidth > 0 && targetHeight > 0 &&
                    (current.PixelWidth != targetWidth || current.PixelHeight != targetHeight))
                {
                    current = Resize(current, targetWidth, targetHeight);
                }

                if (options.RotationDegrees % 360 != 0 || options.FlipHorizontal || options.FlipVertical)
                {
                    current = ApplyOrientation(current, options.RotationDegrees, options.FlipHorizontal, options.FlipVertical);
                }

                if (options.AutoEnhance || options.Brightness || options.Contrast || options.Saturation || options.NormalizeColors || options.NoiseReduction || options.Sharpen)
                {
                    current = ApplyEnhancements(current, options);
                }

                current.Freeze();
                return current;
            });
        }

        public async Task SaveAsync(BitmapSource source, string outputPath)
        {
            await Task.Run(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
                BitmapEncoder encoder = CreateEncoder(outputPath);
                encoder.Frames.Add(BitmapFrame.Create(source));
                using var stream = File.Create(outputPath);
                encoder.Save(stream);
            });
        }

        private static BitmapSource EnsureBgra32(BitmapSource source)
        {
            if (source.Format == PixelFormats.Bgra32)
                return source;

            var converted = new FormatConvertedBitmap();
            converted.BeginInit();
            converted.Source = source;
            converted.DestinationFormat = PixelFormats.Bgra32;
            converted.EndInit();
            converted.Freeze();
            return converted;
        }

        private static BitmapSource CropCenterSquare(BitmapSource source)
        {
            int size = Math.Min(source.PixelWidth, source.PixelHeight);
            int x = (source.PixelWidth - size) / 2;
            int y = (source.PixelHeight - size) / 2;
            var cropped = new CroppedBitmap(source, new Int32Rect(x, y, size, size));
            cropped.Freeze();
            return cropped;
        }

        private static BitmapSource Resize(BitmapSource source, int width, int height)
        {
            var scale = new TransformedBitmap(
                source,
                new ScaleTransform(
                    width / (double)source.PixelWidth,
                    height / (double)source.PixelHeight));
            scale.Freeze();
            return scale;
        }

        private static BitmapSource ApplyOrientation(BitmapSource source, int degrees, bool flipH, bool flipV)
        {
            var transformGroup = new TransformGroup();
            if (flipH || flipV)
            {
                transformGroup.Children.Add(new ScaleTransform(flipH ? -1 : 1, flipV ? -1 : 1));
            }
            if (degrees % 360 != 0)
            {
                transformGroup.Children.Add(new RotateTransform(degrees));
            }

            var transformed = new TransformedBitmap(source, transformGroup);
            transformed.Freeze();
            return transformed;
        }

        private static BitmapSource ApplyEnhancements(BitmapSource source, CoverArtEditOptions options)
        {
            var writable = new WriteableBitmap(source);
            int width = writable.PixelWidth;
            int height = writable.PixelHeight;
            int stride = width * 4;
            byte[] pixels = new byte[height * stride];
            writable.CopyPixels(pixels, stride, 0);

            double brightnessOffset = options.Brightness ? 18 : 0;
            double contrastFactor = options.Contrast ? 1.14 : 1.0;
            double saturationFactor = options.Saturation ? 1.18 : 1.0;
            if (options.AutoEnhance)
            {
                brightnessOffset += 8;
                contrastFactor *= 1.08;
                saturationFactor *= 1.1;
            }

            if (options.NormalizeColors)
            {
                Normalize(pixels);
            }

            if (options.NoiseReduction)
            {
                pixels = BoxBlur(pixels, width, height);
            }

            AdjustPixels(pixels, brightnessOffset, contrastFactor, saturationFactor);

            if (options.Sharpen)
            {
                pixels = Sharpen(pixels, width, height);
            }

            var result = BitmapSource.Create(width, height, writable.DpiX, writable.DpiY, PixelFormats.Bgra32, null, pixels, stride);
            result.Freeze();
            return result;
        }

        private static void AdjustPixels(byte[] pixels, double brightnessOffset, double contrastFactor, double saturationFactor)
        {
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double b = pixels[i];
                double g = pixels[i + 1];
                double r = pixels[i + 2];

                r = ApplyContrastBrightness(r, brightnessOffset, contrastFactor);
                g = ApplyContrastBrightness(g, brightnessOffset, contrastFactor);
                b = ApplyContrastBrightness(b, brightnessOffset, contrastFactor);

                double gray = (r + g + b) / 3.0;
                r = gray + (r - gray) * saturationFactor;
                g = gray + (g - gray) * saturationFactor;
                b = gray + (b - gray) * saturationFactor;

                pixels[i] = ClampToByte(b);
                pixels[i + 1] = ClampToByte(g);
                pixels[i + 2] = ClampToByte(r);
            }
        }

        private static double ApplyContrastBrightness(double value, double brightnessOffset, double contrastFactor)
        {
            value = (value - 128.0) * contrastFactor + 128.0 + brightnessOffset;
            return value;
        }

        private static void Normalize(byte[] pixels)
        {
            byte minB = 255, minG = 255, minR = 255;
            byte maxB = 0, maxG = 0, maxR = 0;

            for (int i = 0; i < pixels.Length; i += 4)
            {
                minB = Math.Min(minB, pixels[i]);
                minG = Math.Min(minG, pixels[i + 1]);
                minR = Math.Min(minR, pixels[i + 2]);
                maxB = Math.Max(maxB, pixels[i]);
                maxG = Math.Max(maxG, pixels[i + 1]);
                maxR = Math.Max(maxR, pixels[i + 2]);
            }

            double rangeB = Math.Max(1, maxB - minB);
            double rangeG = Math.Max(1, maxG - minG);
            double rangeR = Math.Max(1, maxR - minR);

            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = ClampToByte((pixels[i] - minB) * 255.0 / rangeB);
                pixels[i + 1] = ClampToByte((pixels[i + 1] - minG) * 255.0 / rangeG);
                pixels[i + 2] = ClampToByte((pixels[i + 2] - minR) * 255.0 / rangeR);
            }
        }

        private static byte[] BoxBlur(byte[] pixels, int width, int height)
        {
            byte[] result = new byte[pixels.Length];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0, count = 0;
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= height) continue;
                        for (int ox = -1; ox <= 1; ox++)
                        {
                            int nx = x + ox;
                            if (nx < 0 || nx >= width) continue;
                            int idx = (ny * width + nx) * 4;
                            b += pixels[idx];
                            g += pixels[idx + 1];
                            r += pixels[idx + 2];
                            count++;
                        }
                    }

                    int dst = (y * width + x) * 4;
                    result[dst] = (byte)(b / count);
                    result[dst + 1] = (byte)(g / count);
                    result[dst + 2] = (byte)(r / count);
                    result[dst + 3] = pixels[dst + 3];
                }
            }
            return result;
        }

        private static byte[] Sharpen(byte[] pixels, int width, int height)
        {
            byte[] result = new byte[pixels.Length];
            int[,] kernel = { { 0, -1, 0 }, { -1, 5, -1 }, { 0, -1, 0 } };
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0;
                    for (int ky = -1; ky <= 1; ky++)
                    {
                        int ny = Math.Clamp(y + ky, 0, height - 1);
                        for (int kx = -1; kx <= 1; kx++)
                        {
                            int nx = Math.Clamp(x + kx, 0, width - 1);
                            int idx = (ny * width + nx) * 4;
                            int weight = kernel[ky + 1, kx + 1];
                            b += pixels[idx] * weight;
                            g += pixels[idx + 1] * weight;
                            r += pixels[idx + 2] * weight;
                        }
                    }

                    int dst = (y * width + x) * 4;
                    result[dst] = ClampToByte(b);
                    result[dst + 1] = ClampToByte(g);
                    result[dst + 2] = ClampToByte(r);
                    result[dst + 3] = pixels[dst + 3];
                }
            }
            return result;
        }

        private static byte ClampToByte(double value)
        {
            return (byte)Math.Clamp((int)Math.Round(value), 0, 255);
        }

        private static void GetTargetSize(BitmapSource source, CoverArtEditOptions options, out int width, out int height)
        {
            if (string.Equals(options.SizePreset, "Custom", StringComparison.OrdinalIgnoreCase))
            {
                width = Math.Max(1, options.CustomWidth);
                height = Math.Max(1, options.CustomHeight);
                return;
            }

            if (string.Equals(options.SizePreset, "Original", StringComparison.OrdinalIgnoreCase))
            {
                width = source.PixelWidth;
                height = source.PixelHeight;
                return;
            }

            var parts = options.SizePreset.Split('x');
            if (parts.Length == 2 &&
                int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) &&
                int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h))
            {
                width = w;
                height = h;
                return;
            }

            width = source.PixelWidth;
            height = source.PixelHeight;
        }

        private static BitmapEncoder CreateEncoder(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext switch
            {
                ".jpg" or ".jpeg" => new JpegBitmapEncoder { QualityLevel = 95 },
                ".bmp" => new BmpBitmapEncoder(),
                ".gif" => new GifBitmapEncoder(),
                ".tiff" or ".tif" => new TiffBitmapEncoder(),
                _ => new PngBitmapEncoder()
            };
        }
    }
}
