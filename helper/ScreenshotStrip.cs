using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Fluent11Helper
{
    internal static class ScreenshotStrip
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private static IPlayniteAPI api;
        private static Func<Fluent11HelperSettings> getSettings;
        private static Fluent11HelperSettings settings => getSettings();
        private static Plugin plugin;
        private static bool pluginSearched;
        private static Guid currentGame;
        private static int generation;
        private static Guid publishedGame;
        private static readonly List<WeakReference<ScrollViewer>> scrollers = new List<WeakReference<ScrollViewer>>();

        private const double DefaultThumbHeight = 120;
        private const double Gap = 8;

        private const int CacheSize = 150;
        private static readonly Dictionary<string, LinkedListNode<KeyValuePair<string, BitmapSource>>> cache =
            new Dictionary<string, LinkedListNode<KeyValuePair<string, BitmapSource>>>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<KeyValuePair<string, BitmapSource>> cacheOrder = new LinkedList<KeyValuePair<string, BitmapSource>>();

        public static void Register(IPlayniteAPI playniteApi, Func<Fluent11HelperSettings> helperSettings)
        {
            api = playniteApi;
            getSettings = helperSettings;
            EventManager.RegisterClassHandler(typeof(ButtonBase), ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));
            EventManager.RegisterClassHandler(typeof(ScrollViewer), FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler(OnSizeChanged));
            EventManager.RegisterClassHandler(typeof(ScrollViewer), ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnScrollChanged));
        }

        public static void OnGameSelected(Game game)
        {
            currentGame = game?.Id ?? Guid.Empty;
            try
            {
                var trailer = game != null && settings.ShowTrailer ? MediaViewer.TrailerPath(api, game.Id, settings.TrailerMicro) : null;
                if (game == null)
                {
                    generation++;
                    Publish(new List<ShotThumb>());
                    return;
                }

                var items = new List<ShotThumb>();
                if (trailer != null)
                {
                    items.Add(TrailerThumb(trailer, TrailerThumbnails.PathFor(game.Id)));
                }

                items.AddRange(Shots());
                StartAndPublish(items);
            }
            catch (Exception e)
            {
                PublishEmpty(e);
            }
        }

        // An empty strip, never the previous game's: the generation bump drops loaders still running.
        private static void PublishEmpty(Exception e)
        {
            logger.Error(e, "Fluent 11: failed to build the screenshot strip.");
            generation++;
            Publish(new List<ShotThumb>());
        }

        // Tiles show at once and fade in through the theme as their bitmaps arrive.
        private static void StartAndPublish(List<ShotThumb> items)
        {
            Start(() => items);
            Publish(items);
        }

        // The strip follows Screenshot Utilities' display state: placeholders while it loads, else its groups for this game.
        private static List<ShotThumb> Shots()
        {
            var addonSettings = settings.ScreenshotStrip && FindPlugin() != null ? AddonSettings() : null;
            if (addonSettings == null)
            {
                return new List<ShotThumb>();
            }

            if (true.Equals(Reflect.GetMember(addonSettings, "IsViewerControlLoading")))
            {
                var count = (int)Math.Ceiling(SystemParameters.VirtualScreenWidth / (ThumbHeight() * 16 / 9 + Gap));
                if (settings.ScreenshotLimit > 0)
                {
                    count = Math.Min(count, settings.ScreenshotLimit);
                }

                return Enumerable.Range(0, count).Select(a => new ShotThumb { IsPlaceholder = true }).ToList();
            }

            var groups = Reflect.GetMember(addonSettings, "CurrentScreenshotGroups") as IEnumerable;
            var basePath = Reflect.GetMember(groups?.Cast<object>().FirstOrDefault(), "BasePath") as string;
            return basePath?.IndexOf(currentGame.ToString(), StringComparison.OrdinalIgnoreCase) >= 0
                ? Flatten(groups)
                : new List<ShotThumb>();
        }

        private static ShotThumb TrailerThumb(string path, string thumb)
        {
            return new ShotThumb { Path = path, FullPath = path, ThumbPath = thumb, IsVideo = true, IsTrailer = true, Image = Cached(thumb ?? VideoKey(path)) };
        }

        public static void Refresh(Guid gameId, string thumbPath)
        {
            lock (cache)
            {
                foreach (var key in new[] { CacheKey(thumbPath, false), CacheKey(thumbPath, true) })
                {
                    if (cache.TryGetValue(key, out var node))
                    {
                        cacheOrder.Remove(node);
                        cache.Remove(key);
                    }
                }
            }

            if (api != null && gameId == currentGame)
            {
                OnGameSelected(api.Database.Games.Get(gameId));
            }
        }

        private static INotifyPropertyChanged watchedSettings;

        private static Plugin FindPlugin()
        {
            if (!pluginSearched)
            {
                pluginSearched = true;
                plugin = api.Addons.Plugins.FirstOrDefault(a => a.GetType().Assembly.GetName().Name == "ScreenshotUtilities");
            }

            var current = plugin == null ? null : AddonSettings() as INotifyPropertyChanged;
            if (!ReferenceEquals(current, watchedSettings))
            {
                if (watchedSettings != null)
                {
                    watchedSettings.PropertyChanged -= OnAddonSettingsChanged;
                }

                watchedSettings = current;
                if (watchedSettings != null)
                {
                    watchedSettings.PropertyChanged += OnAddonSettingsChanged;
                }
            }

            return plugin;
        }

        private static object AddonSettings()
        {
            return Reflect.GetMember(Reflect.GetMember(plugin, "Settings"), "Settings");
        }

        // Screenshot Utilities' own thumbnail height setting; its default when the plugin is missing.
        private static double ThumbHeight()
        {
            return FindPlugin() != null && Reflect.GetMember(AddonSettings(), "ThumbnailHeight") is int height && height > 0
                ? height
                : DefaultThumbHeight;
        }

        // Twice the shown height keeps thumbnails sharp up to 200% display scaling.
        private static int DecodeHeight()
        {
            return (int)(2 * ThumbHeight());
        }

        private static void OnAddonSettingsChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == "ThumbnailHeight")
            {
                var height = ThumbHeight();
                foreach (var thumb in settings.ScreenshotThumbs)
                {
                    thumb.Height = height;
                }

                return;
            }

            if ((e.PropertyName != "CurrentScreenshotGroups" && e.PropertyName != "IsViewerControlLoading")
                || !settings.ScreenshotStrip || currentGame == Guid.Empty)
            {
                return;
            }

            try
            {
                var items = Shots();
                var current = settings.ScreenshotThumbs.Where(a => !a.IsTrailer);
                if (items.Select(a => a.Path).SequenceEqual(current.Select(a => a.Path), StringComparer.OrdinalIgnoreCase))
                {
                    return;
                }

                items.InsertRange(0, settings.ScreenshotThumbs.Where(a => a.IsTrailer));
                StartAndPublish(items);
            }
            catch (Exception ex)
            {
                // Runs inside the plugin's setters: a throw would stop its display writes half-way.
                PublishEmpty(ex);
            }
        }

        private static void Start(Func<List<ShotThumb>> create)
        {
            var run = ++generation;
            var decode = DecodeHeight();
            Task.Run(() =>
            {
                try
                {
                    var items = create();
                    if (run != generation)
                    {
                        return;
                    }

                    foreach (var item in items.Where(a => a.IsTrailer ? a.ThumbPath != null && a.Image == null : !a.IsPlaceholder && !IsWeb(a.Path)).ToList())
                    {
                        if (run != generation)
                        {
                            return;
                        }

                        item.Image = Load(item.ThumbPath ?? item.Path, decode);
                    }

                    foreach (var item in items.Where(a => a.IsTrailer && a.Image == null))
                    {
                        if (run != generation)
                        {
                            return;
                        }

                        item.Image = LoadVideoFrame(item.Path, decode * 16 / 9);
                    }

                    foreach (var item in items.Where(a => !a.IsPlaceholder && IsWeb(a.Path)))
                    {
                        if (run != generation)
                        {
                            return;
                        }

                        item.Image = Load(item.Path, decode);
                    }
                }
                catch (Exception e)
                {
                    logger.Error(e, "Fluent 11: failed to load screenshot thumbnails.");
                }
            });
        }

        private static void Publish(List<ShotThumb> items)
        {
            // Every publish passes here, so a new game resets the strip once, whichever OnGameSelected runs first.
            if (publishedGame != currentGame)
            {
                publishedGame = currentGame;
                ResetScroll();
            }

            var height = ThumbHeight();
            foreach (var item in items)
            {
                item.Height = height;
            }

            if (settings.ScreenshotThumbs.Count != 0 || items.Count != 0)
            {
                settings.ScreenshotThumbs = items;
            }

            var hasShots = items.Any(a => !a.IsTrailer);
            var hasTrailer = items.Any(a => a.IsTrailer);
            settings.ScreenshotStripTitle = hasShots && hasTrailer
                ? "Media"
                : hasShots
                    ? Application.Current?.TryFindResource("LOC_ScreenshotUtilities_ControlLabel") as string ?? "Screenshots"
                    : hasTrailer ? "Trailer" : string.Empty;
        }

        private static List<ShotThumb> Flatten(IEnumerable groups)
        {
            var items = new List<ShotThumb>();
            var limit = settings.ScreenshotLimit;
            foreach (var group in groups?.Cast<object>() ?? Enumerable.Empty<object>())
            {
                var shots = (Reflect.GetMember(group, "Screenshots") as IEnumerable)?.Cast<object>() ?? Enumerable.Empty<object>();
                var source = Reflect.GetMember(Reflect.GetMember(group, "Provider"), "Name") as string;
                if (settings.ScreenshotOrder == 1)
                {
                    shots = shots.OrderByDescending(FileDate).ToList();
                }

                foreach (var shot in shots)
                {
                    if (limit > 0 && items.Count >= limit)
                    {
                        return items;
                    }

                    var path = Reflect.GetMember(shot, "DisplayThumbnail") as string;
                    if (string.IsNullOrEmpty(path))
                    {
                        continue;
                    }

                    var isVideo = true.Equals(Reflect.GetMember(shot, "IsVideo"));
                    var full = Reflect.GetMember(shot, isVideo ? "VideoPath" : "DisplayPath") as string;
                    items.Add(new ShotThumb
                    {
                        Path = path,
                        FullPath = string.IsNullOrEmpty(full) ? path : full,
                        IsVideo = isVideo,
                        Source = source,
                        Image = Cached(path)
                    });
                }
            }

            return items;
        }

        private static DateTime FileDate(object shot)
        {
            try
            {
                var path = Reflect.GetMember(shot, true.Equals(Reflect.GetMember(shot, "IsVideo")) ? "VideoPath" : "DisplayPath") as string;
                return string.IsNullOrEmpty(path) || IsWeb(path) || !File.Exists(path) ? DateTime.MinValue : File.GetLastWriteTimeUtc(path);
            }
            catch
            {
                return DateTime.MinValue;
            }
        }

        private static bool IsWeb(string path)
        {
            return path.StartsWith("http", StringComparison.OrdinalIgnoreCase);
        }

        private static string CacheKey(string path, bool trim)
        {
            return (trim ? "trim|" : string.Empty) + path;
        }

        private static BitmapSource Cached(string path)
        {
            lock (cache)
            {
                if (cache.TryGetValue(CacheKey(path, settings.ScreenshotTrimBars), out var node))
                {
                    cacheOrder.Remove(node);
                    cacheOrder.AddFirst(node);
                    return node.Value.Value;
                }
            }

            return null;
        }

        private static BitmapSource Load(string path, int decode)
        {
            var trim = settings.ScreenshotTrimBars;
            var key = CacheKey(path, trim);
            var image = Cached(path);
            if (image != null)
            {
                return image;
            }

            try
            {
                byte[] data;
                if (IsWeb(path))
                {
                    using (var client = new SteamWebClient())
                    {
                        data = client.DownloadData(path);
                    }
                }
                else if (File.Exists(path))
                {
                    data = File.ReadAllBytes(path);
                }
                else
                {
                    return null;
                }

                using (var stream = new MemoryStream(data))
                {
                    var height = BitmapFrame.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelHeight;
                    stream.Position = 0;
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    if (height > decode)
                    {
                        bitmap.DecodePixelHeight = decode;
                    }

                    bitmap.StreamSource = stream;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    image = trim ? TrimBars(bitmap) : bitmap;
                }
            }
            catch (Exception e)
            {
                logger.Debug($"Fluent 11: no thumbnail for {path}: {e.Message}");
                return null;
            }

            lock (cache)
            {
                if (!cache.ContainsKey(key))
                {
                    cache[key] = cacheOrder.AddFirst(new KeyValuePair<string, BitmapSource>(key, image));
                    while (cacheOrder.Count > CacheSize)
                    {
                        cache.Remove(cacheOrder.Last.Value.Key);
                        cacheOrder.RemoveLast();
                    }
                }
            }

            return image;
        }

        private static string VideoKey(string path)
        {
            return "video|" + path;
        }

        private static BitmapSource LoadVideoFrame(string path, int size)
        {
            var key = VideoKey(path);
            var image = Cached(key);
            if (image != null)
            {
                return image;
            }

            var thread = new Thread(() =>
            {
                try
                {
                    image = ShellThumbnail(path, size);
                }
                catch (Exception e)
                {
                    logger.Debug($"Fluent 11: no video thumbnail for {path}: {e.Message}");
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            if (!thread.Join(TimeSpan.FromSeconds(10)) || image == null)
            {
                return null;
            }

            if (settings.ScreenshotTrimBars)
            {
                image = TrimBars(image);
            }

            lock (cache)
            {
                if (!cache.ContainsKey(CacheKey(key, settings.ScreenshotTrimBars)))
                {
                    cache[CacheKey(key, settings.ScreenshotTrimBars)] = cacheOrder.AddFirst(
                        new KeyValuePair<string, BitmapSource>(CacheKey(key, settings.ScreenshotTrimBars), image));
                    while (cacheOrder.Count > CacheSize)
                    {
                        cache.Remove(cacheOrder.Last.Value.Key);
                        cacheOrder.RemoveLast();
                    }
                }
            }

            return image;
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig]
            int GetImage(NativeSize size, int flags, out IntPtr bitmap);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize
        {
            public int Width;
            public int Height;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr bindContext,
            [MarshalAs(UnmanagedType.LPStruct)] Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        private const int ThumbnailOnly = 0x8;

        private static BitmapSource ShellThumbnail(string path, int size)
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var factory);
            var handle = IntPtr.Zero;
            try
            {
                if (factory.GetImage(new NativeSize { Width = size, Height = size }, ThumbnailOnly, out handle) != 0 || handle == IntPtr.Zero)
                {
                    return null;
                }

                var source = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                if (source.Format.BitsPerPixel != 32)
                {
                    source = new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);
                }

                var stride = source.PixelWidth * 4;
                var pixels = new byte[stride * source.PixelHeight];
                source.CopyPixels(pixels, stride, 0);
                var result = BitmapSource.Create(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
                result.Freeze();
                return result;
            }
            finally
            {
                if (handle != IntPtr.Zero)
                {
                    DeleteObject(handle);
                }

                Marshal.ReleaseComObject(factory);
            }
        }

        private const int BarThreshold = 24;
        private const int BarEdge = 2;

        private static BitmapSource TrimBars(BitmapSource source)
        {
            try
            {
                var format = source.Format;
                var pixels = format == PixelFormats.Bgr32 || format == PixelFormats.Bgra32 || format == PixelFormats.Pbgra32
                    ? source
                    : new FormatConvertedBitmap(source, PixelFormats.Bgr32, null, 0);
                int width = pixels.PixelWidth, height = pixels.PixelHeight;
                if (width < 32 || height < 32)
                {
                    return source;
                }

                var stride = width * 4;
                var data = new byte[stride * height];
                var copied = new bool[height];

                bool Dark(int x, int y)
                {
                    if (!copied[y])
                    {
                        pixels.CopyPixels(new Int32Rect(0, y, width, 1), data, stride, y * stride);
                        copied[y] = true;
                    }

                    var i = y * stride + x * 4;
                    return data[i] <= BarThreshold && data[i + 1] <= BarThreshold && data[i + 2] <= BarThreshold;
                }

                bool DarkRow(int y)
                {
                    for (var x = 0; x < width; x++)
                    {
                        if (!Dark(x, y))
                        {
                            return false;
                        }
                    }

                    return true;
                }

                var top = BarWidth(height, DarkRow);
                var bottom = top > 0 ? BarWidth(height, i => DarkRow(height - 1 - i)) : 0;
                if (AreBars(top, bottom, height))
                {
                    top += BarEdge;
                    bottom += BarEdge;
                }
                else
                {
                    top = bottom = 0;
                }

                var inner = height - top - bottom;
                bool DarkColumn(int x)
                {
                    for (var y = top; y < top + inner; y++)
                    {
                        if (!Dark(x, y))
                        {
                            return false;
                        }
                    }

                    return true;
                }

                var left = BarWidth(width, DarkColumn);
                var right = left > 0 ? BarWidth(width, i => DarkColumn(width - 1 - i)) : 0;
                if (AreBars(left, right, width))
                {
                    left += BarEdge;
                    right += BarEdge;
                }
                else
                {
                    left = right = 0;
                }

                if (top + bottom + left + right == 0)
                {
                    return source;
                }

                var cropped = new CroppedBitmap(source, new Int32Rect(left, top, width - left - right, inner));
                cropped.Freeze();
                return cropped;
            }
            catch (Exception)
            {
                return source;
            }
        }

        private static int BarWidth(int size, Func<int, bool> isDark)
        {
            var limit = size / 4;
            var minBright = Math.Max(3, size / 16);
            var bar = 0;
            var bright = 0;
            for (var i = 0; i < limit; i++)
            {
                if (isDark(i))
                {
                    bar = i + 1;
                    bright = 0;
                }
                else if (bar == 0 || ++bright >= minBright)
                {
                    return bar;
                }
            }

            return -1;
        }

        private static bool AreBars(int first, int second, int size)
        {
            return first >= 2 && second >= 2 && Math.Abs(first - second) <= Math.Max(2, size / 50);
        }

        private static void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!e.WidthChanged || !(sender is ScrollViewer scroller) || !"Fluent11ShotScroller".Equals(scroller.Tag))
            {
                return;
            }

            // A scroller has an offset only after its first layout, which raises SizeChanged, so this registers every one ResetScroll needs.
            if (!scrollers.Any(a => a.TryGetTarget(out var known) && known == scroller))
            {
                scrollers.Add(new WeakReference<ScrollViewer>(scroller));
            }
        }

        private static void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (!(sender is ScrollViewer scroller) || !"Fluent11ShotScroller".Equals(scroller.Tag) || !(scroller.Parent is Panel strip))
            {
                return;
            }

            foreach (var button in strip.Children.OfType<ButtonBase>())
            {
                switch (button.Tag as string)
                {
                    case "Fluent11ShotLeft":
                        button.IsEnabled = scroller.HorizontalOffset > 1;
                        break;
                    case "Fluent11ShotRight":
                        button.IsEnabled = scroller.HorizontalOffset < scroller.ScrollableWidth - 1;
                        break;
                }
            }
        }

        // Tiles differ in width, so a page ends on a tile edge: right brings the first cut-off tile to the left edge,
        // left brings the tile cut off on the left as far right as it still fits whole.
        private static double PageTarget(IList<double> widths, double offset, double viewport, double scrollable, bool forward)
        {
            var edges = new List<double>();
            var x = 0.0;
            foreach (var width in widths)
            {
                edges.Add(x);
                x += width + Gap;
            }

            if (forward)
            {
                for (var i = 0; i < edges.Count; i++)
                {
                    if (edges[i] + widths[i] > offset + viewport + 0.5)
                    {
                        // A tile wider than the view is already at the left edge: go on to the next one.
                        var target = edges[i] > offset + 0.5 ? edges[i] : i + 1 < edges.Count ? edges[i + 1] : scrollable;
                        return Math.Min(target, scrollable);
                    }
                }

                return scrollable;
            }

            var left = edges.FindLastIndex(e => e < offset - 0.5);
            if (left < 0)
            {
                return 0;
            }

            var end = edges[left] + widths[left];
            return Math.Min(edges.Where(e => e >= end - viewport - 0.5).DefaultIfEmpty(edges[left]).First(), edges[left]);
        }

        private const double ScrollAnimationMs = 250;
        private static readonly ConditionalWeakTable<ScrollViewer, ScrollAnimation> scrollAnimations = new ConditionalWeakTable<ScrollViewer, ScrollAnimation>();

        private class ScrollAnimation
        {
            public double From;
            public double To;
            public DateTime Started;
            public EventHandler Handler;
        }

        private static void ResetScroll()
        {
            scrollers.RemoveAll(a => !a.TryGetTarget(out _));
            foreach (var reference in scrollers)
            {
                if (reference.TryGetTarget(out var scroller))
                {
                    if (scrollAnimations.TryGetValue(scroller, out var animation))
                    {
                        StopScroll(animation);
                    }

                    scroller.ScrollToHorizontalOffset(0);
                }
            }
        }

        private static void StopScroll(ScrollAnimation animation)
        {
            if (animation.Handler != null)
            {
                CompositionTarget.Rendering -= animation.Handler;
                animation.Handler = null;
            }
        }

        private static void SmoothScrollTo(ScrollViewer scroller, double target)
        {
            var animation = scrollAnimations.GetOrCreateValue(scroller);
            StopScroll(animation);

            if (!SystemParameters.ClientAreaAnimation)
            {
                scroller.ScrollToHorizontalOffset(target);
                return;
            }

            animation.From = scroller.HorizontalOffset;
            animation.To = target;
            animation.Started = DateTime.UtcNow;
            animation.Handler = (s, e) =>
            {
                var t = Math.Min(1.0, (DateTime.UtcNow - animation.Started).TotalMilliseconds / ScrollAnimationMs);
                var eased = 1 - Math.Pow(1 - t, 3);
                scroller.ScrollToHorizontalOffset(animation.From + (animation.To - animation.From) * eased);
                if (t >= 1 && animation.Handler != null)
                {
                    CompositionTarget.Rendering -= animation.Handler;
                    animation.Handler = null;
                }
            };
            CompositionTarget.Rendering += animation.Handler;
        }

        private static void OnClick(object sender, RoutedEventArgs e)
        {
            var tag = (sender as FrameworkElement)?.Tag as string;
            if (tag == null || !tag.StartsWith("Fluent11Shot", StringComparison.Ordinal) || !(sender is FrameworkElement button))
            {
                return;
            }

            e.Handled = true;
            try
            {
                if (tag == "Fluent11ShotOpen")
                {
                    if (button.DataContext is ShotThumb thumb && settings.ScreenshotThumbs is IList<ShotThumb> all)
                    {
                        var items = all.Where(a => settings.ScreenshotFullScreen ? !a.IsPlaceholder : a.IsTrailer).ToList();
                        MediaViewer.Open(button, items, items.IndexOf(thumb), settings.VideoStartMuted);
                    }
                }
                else if (button.Parent is Panel strip && strip.Children.OfType<ScrollViewer>().FirstOrDefault() is ScrollViewer scroller)
                {
                    var basis = scrollAnimations.TryGetValue(scroller, out var running) && running.Handler != null ? running.To : scroller.HorizontalOffset;
                    var widths = settings.ScreenshotThumbs.Select(a => a.Width).ToList();
                    SmoothScrollTo(scroller, PageTarget(widths, basis, scroller.ViewportWidth, scroller.ScrollableWidth, tag == "Fluent11ShotRight"));
                }
            }
            catch (Exception ex)
            {
                logger.Error(ex, "Fluent 11: screenshot action failed.");
            }
        }
    }

    public class ShotThumb : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        private BitmapSource image;
        public BitmapSource Image
        {
            get => image;
            set
            {
                image = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Image)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Width)));
            }
        }

        private double height;
        public double Height
        {
            get => height;
            set
            {
                height = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Height)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Width)));
            }
        }

        // The image's own shape at the strip's height; 16:9 until it has loaded.
        public double Width => height * (image?.PixelHeight > 0 ? (double)image.PixelWidth / image.PixelHeight : 16.0 / 9);

        public bool IsVideo { get; set; }
        public bool IsTrailer { get; set; }
        public bool IsPlaceholder { get; set; }
        internal string Path { get; set; }
        internal string ThumbPath { get; set; }
        internal string FullPath { get; set; }
        internal string Source { get; set; }
    }
}
