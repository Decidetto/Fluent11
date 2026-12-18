using Playnite.SDK;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Fluent11Helper
{
    internal class UnlocksWidget
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string WidgetFile = "Fluent11\\Widgets\\Fluent11WidgetUnlocks.xaml";

        private const int UnlockDays = 30;
        private const int UnlockMonths = 12;
        private const int ThemeSummaryLimit = 10;
        private const double MinBarFraction = 0.04;

        private readonly IPlayniteAPI api;
        private readonly Func<Fluent11HelperSettings> settings;
        private readonly Action saveSettings;
        private ItemsControl bars;
        private ToggleButton daysTab;
        private TextBlock summary;
        private TextBlock start;
        private TextBlock end;
        private Dictionary<DateTime, int> counts;
        private IEnumerable achievements;
        private PageFlyout flyout;

        public UnlocksWidget(IPlayniteAPI api, Func<Fluent11HelperSettings> settings, Action saveSettings)
        {
            this.api = api;
            this.settings = settings;
            this.saveSettings = saveSettings;
        }

        public FrameworkElement Load(string themeDir)
        {
            try
            {
                FrameworkElement root;
                using (var stream = File.OpenRead(Path.Combine(themeDir, WidgetFile)))
                {
                    root = (FrameworkElement)XamlReader.Load(stream);
                }

                bars = root.FindName("UnlockBars") as ItemsControl;
                daysTab = root.FindName("UnlockDaysTab") as ToggleButton;
                summary = root.FindName("UnlockSummary") as TextBlock;
                start = root.FindName("UnlockStart") as TextBlock;
                end = root.FindName("UnlockEnd") as TextBlock;
                if (root.FindName("UnlockFlyout") is Popup popup && bars != null)
                {
                    flyout = new PageFlyout(popup);
                    FrameworkElement pressed = null;
                    bars.PreviewMouseLeftButtonDown += (s, e) => pressed = FindBar(e.OriginalSource as DependencyObject);
                    bars.MouseLeftButtonUp += (s, e) =>
                    {
                        var bar = FindBar(e.OriginalSource as DependencyObject);
                        if (bar != null && bar == pressed)
                        {
                            OpenFlyout(bar);
                        }

                        pressed = null;
                    };
                    root.IsVisibleChanged += (s, e) =>
                    {
                        if (!root.IsVisible)
                        {
                            flyout.Close();
                        }
                    };
                }

                if (daysTab != null)
                {
                    if (settings().AchUnlocksByMonth && root.FindName("UnlockMonthsTab") is ToggleButton monthsTab)
                    {
                        monthsTab.IsChecked = true;
                    }

                    daysTab.Checked += (s, e) => UnlockRangeChanged();
                    daysTab.Unchecked += (s, e) => UnlockRangeChanged();
                }

                return root;
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to load the unlocks widget.");
                bars = null;
                return null;
            }
        }

        internal static Dictionary<DateTime, int> GetUnlockCounts(IPlayniteAPI api)
        {
            var service = Reflect.GetMember(AchievementsPage.FindPlayniteAchievements(api), "AchievementDataService");
            var method = FindUnlockSummaryMethod(service);
            var summary = method?.Invoke(service, method.GetParameters().Length == 2
                ? new object[] { ThemeSummaryLimit, true }
                : new object[] { ThemeSummaryLimit });
            if (!(Reflect.GetMember(summary, "GlobalUnlockCountsByDate") is IDictionary counts))
            {
                return null;
            }

            var copy = new Dictionary<DateTime, int>();
            foreach (DictionaryEntry entry in counts)
            {
                if (entry.Key is DateTime day && entry.Value is int count)
                {
                    copy[day.Date] = count;
                }
            }

            return copy;
        }

        internal static MethodInfo FindUnlockSummaryMethod(object service)
        {
            var type = service?.GetType();
            return type?.GetMethod("GetCachedSummaryDataForOverview", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(int), typeof(bool) }, null)
                ?? type?.GetMethod("GetCachedSummaryDataForTheme", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(int) }, null);
        }

        public void Update(object data)
        {
            if (bars == null)
            {
                return;
            }

            achievements = Reflect.GetMember(data, "AllAchievementsRarityAsc") as IEnumerable;
            flyout?.Close();
            try
            {
                counts = GetUnlockCounts(api);
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to read Playnite Achievements unlock history.");
                counts = null;
            }

            ShowUnlocks();
        }

        private void UnlockRangeChanged()
        {
            flyout?.Close();
            ShowUnlocks();
            var byMonth = daysTab?.IsChecked == false;
            var options = settings();
            if (options.AchUnlocksByMonth != byMonth)
            {
                options.AchUnlocksByMonth = byMonth;
                saveSettings();
            }
        }

        private void ShowUnlocks()
        {
            if (bars == null)
            {
                return;
            }

            var days = daysTab?.IsChecked != false;
            var culture = CultureInfo.GetCultureInfo("en-US");
            var today = DateTime.Today;
            var points = new List<KeyValuePair<DateTime, int>>();
            if (days)
            {
                for (var day = today.AddDays(1 - UnlockDays); day <= today; day = day.AddDays(1))
                {
                    points.Add(new KeyValuePair<DateTime, int>(day, counts != null && counts.TryGetValue(day, out var count) ? count : 0));
                }
            }
            else
            {
                var month = new DateTime(today.Year, today.Month, 1);
                for (var start = month.AddMonths(1 - UnlockMonths); start <= month; start = start.AddMonths(1))
                {
                    var end = start.AddMonths(1);
                    var sum = counts?.Where(a => a.Key >= start && a.Key < end).Sum(a => a.Value) ?? 0;
                    points.Add(new KeyValuePair<DateTime, int>(start, sum));
                }
            }

            var max = points.Max(a => a.Value);
            bars.ItemsSource = points.Select(a => new UnlockBar(
                max > 0 && a.Value > 0 ? Math.Max(MinBarFraction, (double)a.Value / max) : 0,
                (days ? a.Key.ToString("M", culture) : a.Key.ToString("Y", culture)) + " · " + Achievements(a.Value),
                a.Key, days ? a.Key.AddDays(1) : a.Key.AddMonths(1), days, a.Value > 0 && achievements != null)).ToList();

            var total = points.Sum(a => a.Value);
            if (summary != null)
            {
                summary.Text = counts == null ? "No data from Playnite Achievements"
                    : Achievements(total) + (days ? " in the last 30 days" : " in the last 12 months");
            }

            if (start != null)
            {
                start.Text = days ? points[0].Key.ToString("M", culture) : points[0].Key.ToString("MMM yyyy", culture);
            }

            if (end != null)
            {
                end.Text = days ? "Today" : "This month";
            }
        }

        private static FrameworkElement FindBar(DependencyObject element)
        {
            for (var current = element; current != null; current = current is Visual ? VisualTreeHelper.GetParent(current) : null)
            {
                if (current is FrameworkElement bar && bar.Tag as string == "UnlockBar")
                {
                    return bar;
                }
            }

            return null;
        }

        private void OpenFlyout(FrameworkElement column)
        {
            if (flyout == null)
            {
                return;
            }

            if (!(column.DataContext is UnlockBar bar) || !bar.Clickable || flyout.IsOpenAt(column))
            {
                return;
            }

            var culture = CultureInfo.GetCultureInfo("en-US");
            var unlocked = new List<KeyValuePair<DateTime, object>>();
            try
            {
                foreach (var achievement in achievements)
                {
                    if (!(Reflect.GetMember(achievement, "Unlocked") is bool isUnlocked && isUnlocked))
                    {
                        continue;
                    }

                    if (UnlockTime(achievement) is DateTime time && time >= bar.Start && time < bar.End)
                    {
                        unlocked.Add(new KeyValuePair<DateTime, object>(time, achievement));
                    }
                }
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to list unlocks of a day or month.");
                return;
            }

            if (unlocked.Count == 0)
            {
                return;
            }

            var rows = unlocked.OrderByDescending(a => a.Key)
                .Select(a => UnlockRow.From(a.Value, bar.IsDay
                    ? a.Key.ToString("t", CultureInfo.CurrentCulture)
                    : a.Key.ToString("MMM d", culture) + ", " + a.Key.ToString("t", CultureInfo.CurrentCulture)))
                .ToList();
            var title = (bar.IsDay ? bar.Start.ToString("M", culture) : bar.Start.ToString("Y", culture)) + " · " + Achievements(rows.Count);
            flyout.Open(column, new UnlockFlyoutContent(title, rows));
        }

        private static DateTime? UnlockTime(object item)
        {
            if (Reflect.GetMember(item, "UnlockTimeLocal") is DateTime local)
            {
                return local;
            }

            return Reflect.GetMember(item, "UnlockTimeUtc") is DateTime utc ? utc.ToLocalTime() : (DateTime?)null;
        }

        private static string Achievements(int count)
        {
            return count.ToString("N0", CultureInfo.CurrentCulture) + (count == 1 ? " achievement" : " achievements");
        }

        public sealed class UnlockBar
        {
            public UnlockBar(double fraction, string tip, DateTime start, DateTime end, bool isDay, bool clickable)
            {
                Filled = new GridLength(fraction, GridUnitType.Star);
                Empty = new GridLength(1 - fraction, GridUnitType.Star);
                Tip = tip;
                Start = start;
                End = end;
                IsDay = isDay;
                Clickable = clickable;
            }

            public DateTime Start { get; }
            public DateTime End { get; }
            public bool IsDay { get; }
            public bool Clickable { get; }
            public GridLength Filled { get; }
            public GridLength Empty { get; }
            public string Tip { get; }
        }
    }
}
