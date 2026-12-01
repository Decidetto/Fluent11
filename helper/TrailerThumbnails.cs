using Playnite.SDK;
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Fluent11Helper
{
    internal static class TrailerThumbnails
    {
        private static readonly ILogger logger = LogManager.GetLogger();

        private const int Width = 432;
        private const int Height = 243;
        private const int Quality = 85;

        private static string folder;
        private static readonly HashSet<Guid> ids = new HashSet<Guid>();

        public static string FileFilter => "Images|*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.avif";

        public static void Register(string dataPath)
        {
            folder = Path.Combine(dataPath, "TrailerThumbnails");
            try
            {
                Directory.CreateDirectory(folder);
                foreach (var file in Directory.GetFiles(folder, "*.jpg"))
                {
                    if (Guid.TryParse(Path.GetFileNameWithoutExtension(file), out var id))
                    {
                        ids.Add(id);
                    }
                }
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to read the trailer thumbnails folder.");
            }
        }

        public static bool Has(Guid id)
        {
            return ids.Contains(id);
        }

        public static string PathFor(Guid id)
        {
            if (folder == null || !ids.Contains(id))
            {
                return null;
            }

            return Path.Combine(folder, id + ".jpg");
        }

        public static bool Set(Guid id, string source)
        {
            if (folder == null || string.IsNullOrEmpty(source) || !File.Exists(source))
            {
                return false;
            }

            try
            {
                var bytes = Convert(File.ReadAllBytes(source));
                var path = Path.Combine(folder, id + ".jpg");
                File.WriteAllBytes(path, bytes);
                ids.Add(id);
                ScreenshotStrip.Refresh(id, path);
                return true;
            }
            catch (Exception e)
            {
                logger.Error(e, $"Fluent 11: failed to set the trailer thumbnail for {id}.");
                return false;
            }
        }

        public static void Remove(IEnumerable<Guid> games)
        {
            foreach (var id in games)
            {
                try
                {
                    var path = Path.Combine(folder, id + ".jpg");
                    ids.Remove(id);
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }

                    ScreenshotStrip.Refresh(id, path);
                }
                catch (Exception e)
                {
                    logger.Error(e, $"Fluent 11: failed to remove the trailer thumbnail for {id}.");
                }
            }
        }

        private static byte[] Convert(byte[] data)
        {
            int width;
            int height;
            using (var stream = new MemoryStream(data))
            {
                var frame = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                width = frame.PixelWidth;
                height = frame.PixelHeight;
            }

            var cropWidth = Math.Min(width, height * 16.0 / 9);
            var decodeWidth = (int)Math.Ceiling(width * Width / cropWidth);
            BitmapSource source;
            using (var stream = new MemoryStream(data))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                if (decodeWidth < width)
                {
                    image.DecodePixelWidth = decodeWidth;
                }

                image.StreamSource = stream;
                image.EndInit();
                image.Freeze();
                source = image;
            }

            var scale = Math.Max((double)Width / source.PixelWidth, (double)Height / source.PixelHeight);
            var scaledWidth = source.PixelWidth * scale;
            var scaledHeight = source.PixelHeight * scale;
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(Brushes.Black, null, new Rect(0, 0, Width, Height));
                context.DrawImage(source, new Rect((Width - scaledWidth) / 2, (Height - scaledHeight) / 2, scaledWidth, scaledHeight));
            }

            var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            var encoder = new JpegBitmapEncoder { QualityLevel = Quality };
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var output = new MemoryStream())
            {
                encoder.Save(output);
                return output.ToArray();
            }
        }
    }
}
