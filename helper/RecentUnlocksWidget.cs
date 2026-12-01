using Playnite.SDK;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace Fluent11Helper
{
    internal class RecentUnlocksWidget
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string WidgetFile = "Fluent11\\Widgets\\Fluent11WidgetRecentUnlocks.xaml";
        private const int ShowcaseCount = 6;

        private readonly IPlayniteAPI api;
        private ItemsControl showcase;
        private int loadVersion;

        public RecentUnlocksWidget(IPlayniteAPI api)
        {
            this.api = api;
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

                showcase = root.FindName("Showcase") as ItemsControl;
                return root;
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to load the recent unlocks widget.");
                showcase = null;
                return null;
            }
        }

        public void Update(object data)
        {
            if (showcase == null || data == null)
            {
                return;
            }

            var version = ++loadVersion;
            Task.Run(() => LoadRarestUnlocked(api, ShowcaseCount)).ContinueWith(task =>
            {
                if (version != loadVersion)
                {
                    return;
                }

                if (task.Exception != null)
                {
                    logger.Error(task.Exception.GetBaseException(), "Fluent 11: failed to read the rarest unlocked achievements, showing recent ones.");
                }

                showcase.ItemsSource = task.Exception == null && task.Result != null ? task.Result
                    : (Reflect.GetMember(data, "RarestRecentUnlocksTop10") as IEnumerable)?.Cast<object>().Take(ShowcaseCount).ToList();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private static List<object> LoadRarestUnlocked(IPlayniteAPI api, int count)
        {
            var service = AchievementQueries.Service(api);
            if (!AchievementQueries.IsAvailable(service))
            {
                return null;
            }

            var rows = AchievementQueries.Read(service, AchievementQueries.RarestUnlocked(service, count));
            return AchievementQueries.Details(api, service, rows)?.Cast<object>().ToList();
        }
    }
}
