using Playnite.SDK;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace Fluent11Helper
{
    internal class AchOverviewWidget
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string WidgetFile = "Fluent11\\Widgets\\Fluent11WidgetAchOverview.xaml";

        private const double RingSize = 96;
        private const double RingThickness = 8;

        private readonly IPlayniteAPI api;
        private System.Windows.Shapes.Path ring;
        private TextBlock ringPercent;
        private TextBlock rankText;
        private TextBlock nextRankText;
        private readonly Dictionary<string, MethodInfo> scoringMethods = new Dictionary<string, MethodInfo>();

        public AchOverviewWidget(IPlayniteAPI api)
        {
            this.api = api;
        }

        public FrameworkElement Load(string themeDir)
        {
            try
            {
                FrameworkElement root;
                using (var stream = File.OpenRead(System.IO.Path.Combine(themeDir, WidgetFile)))
                {
                    root = (FrameworkElement)XamlReader.Load(stream);
                }

                ring = root.FindName("ProgressRing") as System.Windows.Shapes.Path;
                ringPercent = root.FindName("RingPercent") as TextBlock;
                rankText = root.FindName("RankText") as TextBlock;
                nextRankText = root.FindName("NextRankText") as TextBlock;
                return root;
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to load the achievements overview widget.");
                ring = null;
                ringPercent = null;
                rankText = null;
                nextRankText = null;
                return null;
            }
        }

        public void Update(object data)
        {
            if (data == null)
            {
                return;
            }

            UpdateRing(Reflect.GetMember(data, "TotalOverall"));
            UpdateRank(data, Reflect.GetMember(data, "CollectorScore"));
        }

        private void UpdateRing(object totals)
        {
            var unlocked = Reflect.GetMember(totals, "Unlocked") is int u ? u : 0;
            var total = Reflect.GetMember(totals, "Total") is int t ? t : 0;
            var fraction = total > 0 ? Math.Min(1.0, (double)unlocked / total) : 0;

            if (ringPercent != null)
            {
                ringPercent.Text = total > 0 ? Math.Floor(fraction * 100).ToString(CultureInfo.CurrentCulture) + " %" : "–";
            }

            if (ring == null)
            {
                return;
            }

            var center = RingSize / 2;
            var radius = (RingSize - RingThickness) / 2;
            Geometry geometry = null;
            if (fraction >= 1)
            {
                geometry = new EllipseGeometry(new Point(center, center), radius, radius);
            }
            else if (fraction > 0)
            {
                var angle = fraction * 2 * Math.PI;
                var end = new Point(center + radius * Math.Sin(angle), center - radius * Math.Cos(angle));
                var figure = new PathFigure { StartPoint = new Point(center, center - radius), IsClosed = false };
                figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, fraction > 0.5, SweepDirection.Clockwise, true));
                geometry = new PathGeometry(new[] { figure });
            }

            geometry?.Freeze();
            ring.Data = geometry;
        }

        private void UpdateRank(object data, object score)
        {
            if (rankText == null || !(score is int value))
            {
                return;
            }

            var snapshot = CallScoring("AchievementLevelCalculator", "CalculateModern", value);
            var rank = Reflect.GetMember(snapshot, "Rank") as string ?? Reflect.GetMember(data, "CollectorRank") as string;
            var current = CallScoring("AchievementRankPresentation", "FormatRank", rank) as string;
            if (!string.IsNullOrEmpty(current))
            {
                rankText.Text = current;
            }

            if (nextRankText == null)
            {
                return;
            }

            var next = CallScoring("AchievementRankPresentation", "FormatRank", Reflect.GetMember(snapshot, "NextRank") as string) as string;
            var nextLevel = Reflect.GetMember(snapshot, "RankEndLevel") is int end ? end + 1 : 0;
            var isMax = Reflect.GetMember(snapshot, "IsMaxLevel") is bool max && max;
            if (string.IsNullOrEmpty(next) || nextLevel <= 0 || isMax)
            {
                nextRankText.Visibility = Visibility.Collapsed;
                return;
            }

            nextRankText.Text = "Next: " + next + " at level " + nextLevel.ToString(CultureInfo.CurrentCulture);
            nextRankText.Visibility = Visibility.Visible;
        }

        private object CallScoring<T>(string type, string method, T argument)
        {
            if (argument == null)
            {
                return null;
            }

            try
            {
                var key = type + "." + method;
                if (!scoringMethods.TryGetValue(key, out var info))
                {
                    info = AchievementsPage.FindPlayniteAchievements(api)?.GetType().Assembly
                        .GetType("PlayniteAchievements.Models.Achievements.Scoring." + type)?
                        .GetMethod(method, new[] { typeof(T) });
                    scoringMethods[key] = info;
                }

                return info?.Invoke(null, new object[] { argument });
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to call Playnite Achievements " + type + "." + method + ".");
                return null;
            }
        }
    }
}
