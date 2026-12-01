using Playnite.SDK;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        private ItemsControl showcase;
        private object rarityList;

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
                rarityList = null;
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

            var all = Reflect.GetMember(data, "AllAchievementsRarityAsc");
            if (all != null && ReferenceEquals(all, rarityList))
            {
                return;
            }

            rarityList = all;
            List<object> items;
            if (all is IEnumerable list)
            {
                items = list.Cast<object>()
                    .Where(a => Reflect.GetMember(a, "Unlocked") is bool unlocked && unlocked)
                    .OrderBy(a => Reflect.GetMember(a, "RaritySortValue") is double value ? value : double.MaxValue)
                    .Take(ShowcaseCount)
                    .ToList();
            }
            else
            {
                items = (Reflect.GetMember(data, "RarestRecentUnlocksTop10") as IEnumerable)?.Cast<object>().Take(ShowcaseCount).ToList()
                    ?? new List<object>();
            }

            showcase.ItemsSource = items;
        }
    }
}
