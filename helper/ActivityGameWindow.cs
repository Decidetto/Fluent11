using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;

namespace Fluent11Helper
{
    internal static class ActivityGameWindow
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string WindowFile = "Fluent11\\Windows\\Fluent11ActivityGameWindow.xaml";
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
        private const double MinBarFraction = 0.04;

        public static void Show(IPlayniteAPI api, string themeDir, Guid gameId, Func<Fluent11HelperSettings> settings, Action saveSettings)
        {
            var game = api.Database.Games.Get(gameId);
            if (game == null)
            {
                return;
            }

            try
            {
                object content;
                using (var stream = File.OpenRead(Path.Combine(themeDir, WindowFile)))
                {
                    content = XamlReader.Load(stream);
                }

                var model = new ActivityGameModel
                {
                    Name = game.Name,
                    Cover = GameText.CoverPath(api, game),
                    PlayniteTimeTip = "Playnite: " + GameText.Time(game.Playtime)
                };
                var chart = new ActivityChart(settings, saveSettings);
                var window = FlyoutWindow.Create(api, "Activity", content, model, 1040, 580);
                chart.Attach(content as FrameworkElement, themeDir);
                Action<ActivitySession> select = session =>
                {
                    foreach (var item in model.Sessions)
                    {
                        item.IsSelected = item == session;
                    }

                    chart.SetSession(session);
                };

                window.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
                {
                    var element = e.OriginalSource as FrameworkElement;
                    switch (element?.Tag as string)
                    {
                        case "ActivitySelectSession":
                            if (element.DataContext is ActivitySession session)
                            {
                                select(session);
                            }

                            e.Handled = true;
                            break;
                        case "ActivityDay":
                            if (element.DataContext is ActivityBar bar)
                            {
                                var first = model.Sessions.FirstOrDefault(a => a.Data.Start >= bar.Start && a.Data.Start < bar.End);
                                if (first != null)
                                {
                                    select(first);
                                }
                            }

                            e.Handled = true;
                            break;
                        case "ActivityEditOriginal":
                            window.Close();
                            OpenOriginal(api, game);
                            e.Handled = true;
                            break;
                    }
                }));

                var folder = ActivityData.FindFolder(api);
                Task.Run(() => ActivityData.ReadGame(folder, gameId)).ContinueWith(task =>
                {
                    if (task.Exception != null)
                    {
                        logger.Error(task.Exception, "Fluent 11: failed to read GameActivity data.");
                    }

                    var data = task.Exception == null ? task.Result : null;
                    Fill(model, data, ActivityData.IgnoreSessionSeconds(api));
                    select(model.Sessions.FirstOrDefault());
                }, TaskScheduler.FromCurrentSynchronizationContext());
                window.Show();
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to open activity window.");
                OpenOriginal(api, game);
            }
        }

        private static void Fill(ActivityGameModel model, ActivityGameData data, ulong minSeconds)
        {
            var sessions = data?.Sessions.Where(a => a.Seconds > minSeconds).OrderByDescending(a => a.Start).ToList() ?? new List<ActivitySessionData>();
            ulong total = 0;
            foreach (var session in sessions)
            {
                total += session.Seconds;
            }

            model.Sessions = sessions.Select(a => new ActivitySession(a)).ToList();
            model.HasData = sessions.Count > 0;
            model.PlayTimeText = GameText.Time(total);
            model.SessionsText = sessions.Count == 0 ? "–" : sessions.Count.ToString("N0", CultureInfo.CurrentCulture) + " · Ø " + GameText.Time(total / (ulong)sessions.Count);
            model.FirstText = sessions.Count == 0 ? "–" : DayText(sessions[sessions.Count - 1].Start);
            model.LastText = sessions.Count == 0 ? "–" : DayText(sessions[0].Start);

            var days = sessions
                .GroupBy(a => a.Start.Date)
                .OrderBy(a => a.Key)
                .Select(a => new { Day = a.Key, Seconds = a.Aggregate(0UL, (sum, x) => sum + x.Seconds) })
                .ToList();
            var max = days.Count == 0 ? 0 : days.Max(a => a.Seconds);
            model.Bars = days.Select(a => new ActivityBar(
                max != 0 ? Math.Max(MinBarFraction, (double)a.Seconds / max) : 0,
                a.Day.ToString("ddd, MMM d", English) + " · " + GameText.Time(a.Seconds),
                a.Day, a.Day.AddDays(1), isDay: true, clickable: true)).ToList();
            model.AxisStart = days.Count == 0 ? string.Empty : DayText(days[0].Day);
            model.AxisEnd = days.Count < 2 ? string.Empty : DayText(days[days.Count - 1].Day);
            model.EmptyText = "GameActivity has not recorded any sessions of this game yet.";
            model.Notify(null);
        }

        private static string DayText(DateTime day)
        {
            var date = day.Date;
            if (date == DateTime.Today)
            {
                return "Today";
            }

            if (date == DateTime.Today.AddDays(-1))
            {
                return "Yesterday";
            }

            return date.Year != DateTime.Today.Year ? date.ToString("MMM d, yyyy", English) : date.ToString("MMM d", English);
        }

        private static void OpenOriginal(IPlayniteAPI api, Game game)
        {
            try
            {
                var label = ResourceProvider.GetString("LOCGameActivityViewGameActivity");
                var plugin = api.Addons.Plugins.FirstOrDefault(a => a.GetType().Assembly.GetName().Name == "GameActivity");
                var games = new List<Game> { game };
                var item = plugin?.GetGameMenuItems(new GetGameMenuItemsArgs { Games = games })?.FirstOrDefault(a => a.Description == label);
                if (item != null)
                {
                    item.Action?.Invoke(new GameMenuItemActionArgs { Games = games, SourceItem = item });
                }
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to open GameActivity window.");
            }
        }
    }
}
