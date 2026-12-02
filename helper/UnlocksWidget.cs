using Playnite.SDK;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

namespace Fluent11Helper
{
    internal class UnlocksWidget
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string WidgetFile = "Fluent11\\Widgets\\Fluent11WidgetUnlocks.xaml";

        private const int UnlockDays = 30;
        private const int UnlockMonths = 12;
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
        private int loadVersion;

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
            var service = AchievementQueries.Service(api);
            if (!AchievementQueries.IsAvailable(service))
            {
                return null;
            }

            // Only the unlocks the chart can show: from the first day of its oldest month.
            var today = DateTime.Today;
            var from = new DateTime(today.Year, today.Month, 1).AddMonths(1 - UnlockMonths);
            var counts = new Dictionary<DateTime, int>();
            foreach (var row in AchievementQueries.Read(service, AchievementQueries.UnlockedSince(service, from)) ?? new object[0])
            {
                if (Reflect.GetMember(row, "UnlockTimeUtc") is DateTime unlocked)
                {
                    var day = DateTime.SpecifyKind(unlocked, DateTimeKind.Utc).ToLocalTime().Date;
                    counts[day] = counts.TryGetValue(day, out var count) ? count + 1 : 1;
                }
            }

            return counts;
        }

        public void Update()
        {
            if (bars == null)
            {
                return;
            }

            var version = ++loadVersion;
            Task.Run(() => GetUnlockCounts(api)).ContinueWith(task =>
            {
                if (version != loadVersion)
                {
                    return;
                }

                if (task.Exception != null)
                {
                    logger.Error(task.Exception.GetBaseException(), "Fluent 11: failed to read Playnite Achievements unlock history.");
                }

                counts = task.Exception == null ? task.Result : null;
                ShowUnlocks();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void UnlockRangeChanged()
        {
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
                (days ? a.Key.ToString("M", culture) : a.Key.ToString("Y", culture)) + " · " + Achievements(a.Value))).ToList();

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

        private static string Achievements(int count)
        {
            return count.ToString("N0", CultureInfo.CurrentCulture) + (count == 1 ? " achievement" : " achievements");
        }

        public sealed class UnlockBar
        {
            public UnlockBar(double fraction, string tip)
            {
                Filled = new GridLength(fraction, GridUnitType.Star);
                Empty = new GridLength(1 - fraction, GridUnitType.Star);
                Tip = tip;
            }

            public GridLength Filled { get; }
            public GridLength Empty { get; }
            public string Tip { get; }
        }
    }
}
