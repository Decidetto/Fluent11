using Playnite.SDK;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Fluent11Helper
{
    internal class ActivityPage
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string PageFile = "Fluent11\\Pages\\Fluent11ActivityPage.xaml";
        private const double MinBarFraction = 0.04;
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

        private readonly IPlayniteAPI api;
        private readonly string themeDir;
        private readonly Func<Fluent11HelperSettings> settings;
        private readonly Action saveSettings;
        private readonly ActivityPageModel model = new ActivityPageModel();
        private Control view;
        private List<ActivityGameData> rawData = new List<ActivityGameData>();
        private List<ActivityGameData> allData = new List<ActivityGameData>();
        private List<ActivityGame> periodGames = new List<ActivityGame>();
        private int loadVersion;
        private DateTime periodStart;
        private Guid selectedGameId;
        private string searchText = string.Empty;
        private DispatcherTimer searchTimer;
        private PageFlyout flyout;
        private readonly ActivityChart chart;

        public const string Glyph = "";

        private static readonly string[] RangeTabNames = { "ActivityWeekTab", "ActivityMonthTab", "ActivityYearTab" };

        private int Range => Math.Max(0, Math.Min(2, settings().ActivityRange));

        public ActivityPage(IPlayniteAPI api, string themeDir, Func<Fluent11HelperSettings> settings, Action saveSettings)
        {
            this.api = api;
            this.themeDir = themeDir;
            this.settings = settings;
            this.saveSettings = saveSettings;
            chart = new ActivityChart(settings, saveSettings);
            periodStart = PeriodStartOf(DateTime.Today, Range);
        }

        public SidebarItem CreateSidebarItem()
        {
            return new SidebarItem
            {
                Title = "Activity",
                Type = SiderbarItemType.View,
                Icon = CreateIcon(),
                Opened = () =>
                {
                    view = view ?? CreateView();
                    CoverFormat.Apply(view);
                    Load();
                    return view;
                }
            };
        }

        private static object CreateIcon()
        {
            var icon = new TextBlock();
            icon.Text = Glyph;
            icon.FontSize = 20;
            icon.SetResourceReference(TextBlock.FontFamilyProperty, "FluentIconFont");
            return icon;
        }

        private Control CreateView()
        {
            var host = PageTools.CreateHost();
            try
            {
                using (var stream = File.OpenRead(Path.Combine(themeDir, PageFile)))
                {
                    host.Content = XamlReader.Load(stream);
                }

                host.DataContext = model;
                host.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnClick));
                var root = host.Content as FrameworkElement;
                if (root?.FindName(RangeTabNames[Range]) is ToggleButton tab)
                {
                    tab.IsChecked = true;
                }

                ConnectFlyout(host, root);
                chart.Attach(root, themeDir);
                PageTools.BindPlayniteSettings(root);
                searchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
                searchTimer.Tick += (s, e) =>
                {
                    searchTimer.Stop();
                    ShowGames();
                };
                if (root?.FindName("SearchBox") is UIElement searchBox)
                {
                    searchBox.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((s, e) =>
                    {
                        searchText = (e.OriginalSource as TextBox)?.Text ?? string.Empty;
                        searchTimer.Stop();
                        searchTimer.Start();
                    }));
                }
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to load activity page.");
                host.Content = new TextBlock
                {
                    Text = "Activity page could not be loaded. See extensions.log for details.",
                    Margin = new Thickness(24, 64, 24, 0)
                };
            }

            return host;
        }

        private void ConnectFlyout(Control host, FrameworkElement root)
        {
            if (!(root?.FindName("DayFlyout") is Popup popup) || !(root.FindName("ActivityBars") is ItemsControl bars))
            {
                return;
            }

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
            popup.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                if ((e.OriginalSource as FrameworkElement)?.DataContext is ActivityFlyoutRow row)
                {
                    flyout.Close();
                    Select(model.Games.FirstOrDefault(a => a.GameId == row.GameId) ?? model.SelectedGame);
                }

                e.Handled = true;
            }));
            host.IsVisibleChanged += (s, e) =>
            {
                if (!host.IsVisible)
                {
                    flyout.Close();
                }
            };
        }

        private static FrameworkElement FindBar(DependencyObject element)
        {
            for (var current = element; current != null; current = current is Visual ? VisualTreeHelper.GetParent(current) : null)
            {
                if (current is FrameworkElement bar && bar.Tag as string == "ActivityBar")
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

            if (!(column.DataContext is ActivityBar bar) || !bar.Clickable || flyout.IsOpenAt(column))
            {
                return;
            }

            var rows = allData
                .SelectMany(g => g.Sessions.Where(s => s.Start >= bar.Start && s.Start < bar.End).Select(s => new { Game = g, Session = s }))
                .OrderBy(a => a.Session.Start)
                .Select(a =>
                {
                    var game = api.Database.Games.Get(a.Game.GameId);
                    var time = bar.IsDay
                        ? a.Session.Start.ToString("t", CultureInfo.CurrentCulture)
                        : a.Session.Start.ToString("MMM d", English) + ", " + a.Session.Start.ToString("t", CultureInfo.CurrentCulture);
                    return new ActivityFlyoutRow(a.Game.GameId, game?.Name ?? a.Game.Name ?? "Unknown game",
                        game == null ? null : GameText.CoverPath(api, game), time, GameText.Time(a.Session.Seconds));
                })
                .ToList();
            if (rows.Count > 0)
            {
                flyout.Open(column, new ActivityFlyoutContent(bar.Tip, rows));
            }
        }

        private void Load()
        {
            var version = ++loadVersion;
            var folder = ActivityData.FindFolder(api);
            Task.Run(() => ActivityData.ReadAll(folder)).ContinueWith(task =>
            {
                if (version != loadVersion)
                {
                    return;
                }

                if (task.Exception != null)
                {
                    logger.Error(task.Exception, "Fluent 11: failed to read GameActivity data.");
                }

                rawData = (task.Exception == null ? task.Result : new List<ActivityGameData>()).Where(g => api.Database.Games.Get(g.GameId) != null).ToList();
                foreach (var session in rawData.SelectMany(g => g.Sessions))
                {
                    session.SourceName = ActivitySession.SourceNameOf(session);
                }

                model.HasData = rawData.Any(g => g.Sessions.Count > 0);
                model.Notify(nameof(ActivityPageModel.HasData));
                ApplyFilter();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static DateTime PeriodStartOf(DateTime day, int range)
        {
            switch (range)
            {
                case 0:
                    var firstDay = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
                    return day.Date.AddDays(-((day.DayOfWeek - firstDay + 7) % 7));
                case 2:
                    return new DateTime(day.Year, 1, 1);
                default:
                    return new DateTime(day.Year, day.Month, 1);
            }
        }

        private static DateTime PeriodEnd(DateTime start, int range)
        {
            switch (range)
            {
                case 2: return start.AddYears(1);
                case 0: return start.AddDays(7);
                default: return start.AddMonths(1);
            }
        }

        private void ApplyFilter()
        {
            var hideHidden = ActivityData.HideHiddenGames(api);
            var minSeconds = ActivityData.IgnoreSessionSeconds(api);
            var excluded = new HashSet<string>(settings().ActivityExcludedSources ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            allData = new List<ActivityGameData>();
            foreach (var data in rawData)
            {
                var game = api.Database.Games.Get(data.GameId);
                if (game == null || (hideHidden && game.Hidden))
                {
                    continue;
                }

                var filtered = new ActivityGameData { GameId = data.GameId, Name = data.Name };
                filtered.Sessions.AddRange(data.Sessions.Where(s => s.Seconds > minSeconds && !excluded.Contains(s.SourceName ?? string.Empty)));
                if (filtered.Sessions.Count > 0)
                {
                    allData.Add(filtered);
                }
            }

            model.IsFilterActive = !hideHidden || Sources().Any(a => excluded.Contains(a));
            model.Notify(nameof(ActivityPageModel.IsFilterActive));
            ShowPeriod();
        }

        private List<string> Sources()
        {
            return rawData
                .SelectMany(g => g.Sessions)
                .Select(s => s.SourceName)
                .Where(a => !string.IsNullOrEmpty(a))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(a => a, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        private IEnumerable<object> BuildFilterMenu()
        {
            var includeHidden = !ActivityData.HideHiddenGames(api);
            yield return FilterOption("Include hidden games", includeHidden, () => ActivityData.SetHideHiddenGames(api, includeHidden));
            var sources = Sources();
            if (sources.Count <= 1)
            {
                yield break;
            }

            yield return new Separator();
            var options = settings();
            foreach (var source in sources)
            {
                var name = source;
                var shown = !(options.ActivityExcludedSources ?? new List<string>()).Contains(name, StringComparer.OrdinalIgnoreCase);
                yield return FilterOption(name, shown, () =>
                {
                    var excluded = options.ActivityExcludedSources ?? new List<string>();
                    excluded.RemoveAll(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
                    if (shown)
                    {
                        excluded.Add(name);
                    }

                    options.ActivityExcludedSources = excluded;
                    saveSettings();
                });
            }
        }

        private MenuItem FilterOption(string header, bool isChecked, Action apply)
        {
            var item = new MenuItem();
            item.Header = header;
            item.IsCheckable = true;
            item.IsChecked = isChecked;
            item.Click += (s, a) =>
            {
                apply();
                ApplyFilter();
            };
            return item;
        }

        private void ShowPeriod()
        {
            flyout?.Close();
            var range = Range;
            var end = PeriodEnd(periodStart, range);
            var sessions = allData.SelectMany(g => g.Sessions.Where(s => s.Start >= periodStart && s.Start < end)).ToList();
            ulong total = 0;
            foreach (var session in sessions)
            {
                total += session.Seconds;
            }

            model.PeriodTitle = PeriodText(periodStart, range);
            model.TotalText = total != 0 ? GameText.Time(total) : string.Empty;
            model.CanGoNext = end <= DateTime.Today;
            ShowBars(sessions, range, end);
            periodGames = allData
                .Select(g => new { Data = g, Sessions = g.Sessions.Where(s => s.Start >= periodStart && s.Start < end).ToList() })
                .Where(a => a.Sessions.Count > 0)
                .Select(a => CreateGame(a.Data, a.Sessions))
                .OrderByDescending(a => a.Seconds)
                .ThenBy(a => a.Name)
                .ToList();
            model.Notify(null);
            ShowGames();
        }

        private static string PeriodText(DateTime start, int range)
        {
            switch (range)
            {
                case 0:
                    var last = start.AddDays(6);
                    if (start.Month != last.Month)
                    {
                        return start.ToString("MMM d", English) + " – " + last.ToString("MMM d", English) + ", " + last.Year;
                    }

                    return start.ToString("MMM d", English) + " – " + last.ToString("%d", English) + ", " + last.Year;
                case 2:
                    return start.Year.ToString(CultureInfo.InvariantCulture);
                default:
                    return start.ToString("Y", English);
            }
        }

        private void ShowBars(List<ActivitySessionData> sessions, int range, DateTime end)
        {
            var current = end > DateTime.Today;
            if (current)
            {
                end = range == 2 ? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1) : DateTime.Today.AddDays(1);
            }

            var totals = new List<KeyValuePair<DateTime, ulong>>();
            var day = periodStart;
            while (day < end)
            {
                var next = range == 2 ? day.AddMonths(1) : day.AddDays(1);
                ulong seconds = 0;
                foreach (var session in sessions.Where(s => s.Start >= day && s.Start < next))
                {
                    seconds += session.Seconds;
                }

                totals.Add(new KeyValuePair<DateTime, ulong>(day, seconds));
                day = range == 2 ? day.AddMonths(1) : day.AddDays(1);
            }

            var max = totals.Count == 0 ? 0 : totals.Max(a => a.Value);
            model.Bars = totals.Select(a => new ActivityBar(
                max != 0 && a.Value != 0 ? Math.Max(MinBarFraction, (double)a.Value / max) : 0,
                (range == 2 ? a.Key.ToString("Y", English) : a.Key.ToString("ddd, MMM d", English)) + " · " + (a.Value != 0 ? GameText.Time(a.Value) : "Not played"),
                a.Key, range == 2 ? a.Key.AddMonths(1) : a.Key.AddDays(1), range != 2, a.Value != 0)).ToList();
            model.AxisStart = range == 2 ? "Jan" : range == 0 ? periodStart.ToString("ddd", English) : periodStart.ToString("MMM d", English);
            var lastDay = totals.Count == 0 ? periodStart : totals[totals.Count - 1].Key;
            model.AxisEnd = current ? (range == 2 ? "This month" : "Today")
                : range == 2 ? "Dec"
                : range == 0 ? lastDay.ToString("ddd", English) : lastDay.ToString("MMM d", English);
        }

        private ActivityGame CreateGame(ActivityGameData data, List<ActivitySessionData> sessions)
        {
            var game = api.Database.Games.Get(data.GameId);
            ulong seconds = 0;
            foreach (var session in sessions)
            {
                seconds += session.Seconds;
            }

            var items = sessions.OrderByDescending(a => a.Start).Select(a => new ActivitySession(a)).ToList();
            return new ActivityGame(data.GameId, game?.Name ?? data.Name ?? "Unknown game", game == null ? null : GameText.CoverPath(api, game), seconds, items);
        }

        private void ShowGames()
        {
            var search = searchText.Trim();
            var games = string.IsNullOrEmpty(search)
                ? periodGames
                : periodGames.Where(a => a.Name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            model.Games = games;
            model.EmptyText = !model.HasData ? "GameActivity has not recorded any sessions yet."
                : periodGames.Count == 0 ? (model.IsFilterActive ? "No games in this period match the filter." : "No games were played in this period.")
                : "No games match the search.";
            model.Notify(nameof(ActivityPageModel.Games));
            model.Notify(nameof(ActivityPageModel.EmptyText));
            Select(games.FirstOrDefault(a => a.GameId == selectedGameId) ?? games.FirstOrDefault());
        }

        private void Select(ActivityGame game)
        {
            foreach (var item in model.Games)
            {
                item.IsSelected = item == game;
            }

            if (game != null)
            {
                selectedGameId = game.GameId;
            }

            model.SelectedGame = game;
            model.Notify(nameof(ActivityPageModel.SelectedGame));
            SelectSession(game?.Sessions.FirstOrDefault());
        }

        private void SelectSession(ActivitySession session)
        {
            foreach (var item in model.SelectedGame?.Sessions ?? new List<ActivitySession>())
            {
                item.IsSelected = item == session;
            }

            model.SelectedSession = session;
            model.Notify(nameof(ActivityPageModel.SelectedSession));
            chart.SetSession(session);
        }

        private void OnClick(object sender, RoutedEventArgs e)
        {
            if (!(e.OriginalSource is ButtonBase button))
            {
                return;
            }

            switch (button.Tag as string)
            {
                case "ActivityFilterMenu":
                    PageTools.ShowMenu(button, BuildFilterMenu());
                    e.Handled = true;
                    break;
                case "ActivityOpenWindow":
                    if (model.SelectedGame != null)
                    {
                        ActivityGameWindow.Show(api, themeDir, model.SelectedGame.GameId, settings, saveSettings);
                    }

                    e.Handled = true;
                    break;
                case "ActivitySelectGame":
                    if (button.DataContext is ActivityGame game)
                    {
                        Select(game);
                    }

                    e.Handled = true;
                    break;
                case "ActivityNext":
                    Move(1);
                    e.Handled = true;
                    break;
                case "ActivityPrevious":
                    Move(-1);
                    e.Handled = true;
                    break;
                case "ActivityWeek":
                case "ActivityMonth":
                case "ActivityYear":
                    SetRange(button.Tag as string == "ActivityWeek" ? 0 : button.Tag as string == "ActivityYear" ? 2 : 1);
                    e.Handled = true;
                    break;
                case "ActivitySelectSession":
                    if (button.DataContext is ActivitySession session)
                    {
                        SelectSession(session);
                    }

                    e.Handled = true;
                    break;
            }
        }

        private void Move(int direction)
        {
            DateTime start;
            switch (Range)
            {
                case 2: start = periodStart.AddYears(direction); break;
                case 0: start = periodStart.AddDays(7 * direction); break;
                default: start = periodStart.AddMonths(direction); break;
            }

            if (start > DateTime.Today)
            {
                return;
            }

            periodStart = start;
            ShowPeriod();
        }

        private void SetRange(int range)
        {
            var options = settings();
            if (options.ActivityRange == range)
            {
                return;
            }

            var day = PeriodEnd(periodStart, Range) > DateTime.Today ? DateTime.Today : periodStart;
            options.ActivityRange = range;
            saveSettings();
            periodStart = PeriodStartOf(day, range);
            ShowPeriod();
        }
    }
}
