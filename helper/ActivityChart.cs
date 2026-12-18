using Playnite.SDK;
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

namespace Fluent11Helper
{
    internal sealed class ActivityChart
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string ChartFile = "Fluent11\\Pages\\Fluent11ActivityChart.xaml";

        private readonly Func<Fluent11HelperSettings> settings;
        private readonly Action saveSettings;
        private readonly ActivityChartModel model = new ActivityChartModel();
        private FrameworkElement chartArea;
        private System.Windows.Shapes.Path chartLine;
        private System.Windows.Shapes.Path chartLine2;
        private System.Windows.Shapes.Path chartLine3;
        private readonly ToggleButton[] metricTabs = new ToggleButton[ActivityMetrics.Count];
        private FrameworkElement hoverLine;
        private FrameworkElement hoverDot;
        private FrameworkElement hoverDot2;
        private FrameworkElement hoverDot3;
        private FrameworkElement hoverCard;
        private TextBlock hoverTime;
        private TextBlock hoverValues;
        private ActivitySession session;
        private List<ActivityPoint> points = new List<ActivityPoint>();
        private int detailsVersion;
        private int shownMetric = -1;
        private double[] pointX = new double[0];
        private double bottom;
        private double top = 1;
        private double ramGb;

        public ActivityChart(Func<Fluent11HelperSettings> settings, Action saveSettings)
        {
            this.settings = settings;
            this.saveSettings = saveSettings;
        }

        public void Attach(FrameworkElement root, string themeDir)
        {
            if (!(root?.FindName("ActivityChartHost") is ContentControl host))
            {
                return;
            }

            try
            {
                FrameworkElement chart;
                using (var stream = File.OpenRead(System.IO.Path.Combine(themeDir, ChartFile)))
                {
                    chart = XamlReader.Load(stream) as FrameworkElement;
                }

                if (chart != null)
                {
                    chart.DataContext = model;
                    host.Content = chart;
                    Connect(chart);
                }
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to load activity chart.");
            }
        }

        private void Connect(FrameworkElement root)
        {
            chartArea = root.FindName("ChartArea") as FrameworkElement;
            chartLine = root.FindName("ChartLine") as System.Windows.Shapes.Path;
            chartLine2 = root.FindName("ChartLine2") as System.Windows.Shapes.Path;
            chartLine3 = root.FindName("ChartLine3") as System.Windows.Shapes.Path;
            hoverLine = root.FindName("HoverLine") as FrameworkElement;
            hoverDot = root.FindName("HoverDot") as FrameworkElement;
            hoverDot2 = root.FindName("HoverDot2") as FrameworkElement;
            hoverDot3 = root.FindName("HoverDot3") as FrameworkElement;
            hoverCard = root.FindName("HoverCard") as FrameworkElement;
            hoverTime = root.FindName("HoverTime") as TextBlock;
            hoverValues = root.FindName("HoverValues") as TextBlock;
            if (chartArea != null)
            {
                chartArea.SizeChanged += (s, e) =>
                {
                    HideReading();
                    Draw();
                };
                chartArea.MouseMove += (s, e) => ShowReading(e.GetPosition(chartArea).X);
                chartArea.MouseLeave += (s, e) => HideReading();
            }

            for (var i = 0; i < metricTabs.Length; i++)
            {
                metricTabs[i] = root.FindName("ActivityMetric" + i) as ToggleButton;
            }

            root.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) =>
            {
                if (e.OriginalSource is ToggleButton tab && tab.Tag as string == "ActivityMetric")
                {
                    var metric = Array.IndexOf(metricTabs, tab);
                    if (metric >= 0 && settings().ActivityMetric != metric)
                    {
                        settings().ActivityMetric = metric;
                        saveSettings();
                        Show();
                    }

                    e.Handled = true;
                }
            }));
        }

        public void SetSession(ActivitySession value)
        {
            session = value;
            var version = ++detailsVersion;
            if (value == null)
            {
                points = new List<ActivityPoint>();
                ramGb = 0;
                model.Hardware = string.Empty;
                Show();
                return;
            }

            var data = value.Data;
            Task.Run(() =>
            {
                ActivityData.ReadHardware(data.Path, data.ConfigurationId, out var ram, out var hardware);
                return Tuple.Create(ActivityData.ReadDetails(data.Path, data.Index), ram, hardware);
            }).ContinueWith(task =>
            {
                if (version != detailsVersion)
                {
                    return;
                }

                var ok = task.Exception == null;
                points = ok ? task.Result.Item1 : new List<ActivityPoint>();
                ramGb = ok ? task.Result.Item2 : 0;
                model.Hardware = ok ? task.Result.Item3 : string.Empty;
                Show();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void Show()
        {
            var available = Enumerable.Range(0, ActivityMetrics.Count).Select(i => ActivityMetrics.HasValues(points, i)).ToArray();
            var metric = Math.Max(0, Math.Min(ActivityMetrics.Count - 1, settings().ActivityMetric));
            if (!available[metric])
            {
                metric = Array.IndexOf(available, true);
            }

            for (var i = 0; i < metricTabs.Length; i++)
            {
                if (metricTabs[i] != null)
                {
                    metricTabs[i].Visibility = available[i] ? Visibility.Visible : Visibility.Collapsed;
                    metricTabs[i].IsChecked = i == metric;
                }
            }

            shownMetric = metric;
            pointX = PointPositions(points, session?.Data);
            HideReading();
            model.HasChart = metric >= 0;
            model.EmptyText = session == null ? string.Empty : "No hardware values were recorded in this session.";
            model.Title = session == null ? "Session" : "Session · " + session.DateText;
            model.Start = session?.StartText ?? string.Empty;
            model.End = session?.EndText ?? string.Empty;
            if (metric >= 0)
            {
                var line1 = ActivityMetrics.Values(points, metric, 0);
                var line2 = ActivityMetrics.Values(points, metric, 1);
                var line3 = ActivityMetrics.Values(points, metric, 2);
                model.Legend1 = ActivityMetrics.Legend(metric, 0, line1, ramGb);
                model.Legend2 = line2.Any(a => a > 0) ? ActivityMetrics.Legend(metric, 1, line2) : string.Empty;
                model.Legend3 = line3.Any(a => a > 0) ? ActivityMetrics.Legend(metric, 2, line3) : string.Empty;
                ActivityMetrics.Scale(metric, line1.Concat(line2).Concat(line3), out bottom, out top);
                model.TopText = ActivityMetrics.Format(metric, top);
                model.BottomText = ActivityMetrics.Format(metric, bottom);
                model.MiddleText = ActivityMetrics.Format(metric, (top + bottom) / 2);
            }

            model.Notify(null);
            Draw();
        }

        private static double[] PointPositions(List<ActivityPoint> points, ActivitySessionData data)
        {
            var count = points.Count;
            var positions = new double[count];
            var start = data?.Start ?? DateTime.MinValue;
            var end = data == null ? start : start.AddSeconds(data.Seconds);
            if (count > 0 && points[count - 1].Time > end)
            {
                end = points[count - 1].Time.Value;
            }

            var timed = data != null && end > start && points.All(a => a.Time.HasValue);
            for (var i = 0; i < count; i++)
            {
                positions[i] = timed
                    ? Math.Max(0, Math.Min(1, (points[i].Time.Value - start).TotalSeconds / (end - start).TotalSeconds))
                    : count == 1 ? 0.5 : (double)i / (count - 1);
            }

            return positions;
        }

        private void Draw()
        {
            if (chartArea == null || chartLine == null)
            {
                return;
            }

            chartLine.Data = shownMetric < 0 ? null : Line(ActivityMetrics.Values(points, shownMetric, 0));
            if (chartLine2 != null)
            {
                chartLine2.Data = shownMetric < 0 ? null : Line(ActivityMetrics.Values(points, shownMetric, 1));
            }

            if (chartLine3 != null)
            {
                chartLine3.Data = shownMetric < 0 ? null : Line(ActivityMetrics.Values(points, shownMetric, 2));
            }
        }

        private Geometry Line(List<double> values)
        {
            var width = chartArea.ActualWidth;
            var height = chartArea.ActualHeight;
            if (values.Count == 0 || values.Count != pointX.Length || width <= 0 || height <= 0 || top <= bottom)
            {
                return null;
            }

            var geometry = new StreamGeometry();
            using (var context = geometry.Open())
            {
                var run = new List<Point>();
                for (var i = 0; i <= values.Count; i++)
                {
                    if (i < values.Count && values[i] > 0)
                    {
                        var x = width * pointX[i];
                        if (run.Count == 0 || x > run[run.Count - 1].X)
                        {
                            run.Add(new Point(x, ValueY(values[i], height)));
                        }
                    }
                    else
                    {
                        DrawRun(context, run);
                        run.Clear();
                    }
                }
            }

            geometry.Freeze();
            return geometry;
        }

        private double ValueY(double value, double height)
        {
            return height - height * (Math.Min(top, Math.Max(bottom, value)) - bottom) / (top - bottom);
        }

        private static void DrawRun(StreamGeometryContext context, List<Point> run)
        {
            if (run.Count == 1)
            {
                var point = run[0];
                context.BeginFigure(new Point(point.X - 1.5, point.Y), isFilled: false, isClosed: true);
                context.ArcTo(new Point(point.X + 1.5, point.Y), new Size(1.5, 1.5), 0, false, SweepDirection.Clockwise, true, true);
                context.ArcTo(new Point(point.X - 1.5, point.Y), new Size(1.5, 1.5), 0, false, SweepDirection.Clockwise, true, true);
            }
            else if (run.Count >= 2)
            {
                // Monotone cubic: harmonic-mean tangents keep the curve from overshooting the samples.
                var count = run.Count;
                var slopes = new double[count - 1];
                for (var i = 0; i < count - 1; i++)
                {
                    slopes[i] = (run[i + 1].Y - run[i].Y) / (run[i + 1].X - run[i].X);
                }

                var tangents = new double[count];
                tangents[0] = slopes[0];
                tangents[count - 1] = slopes[count - 2];
                for (var i = 1; i < count - 1; i++)
                {
                    var before = slopes[i - 1];
                    var after = slopes[i];
                    tangents[i] = before * after <= 0 ? 0 : 2 * before * after / (before + after);
                }

                context.BeginFigure(run[0], isFilled: false, isClosed: false);
                for (var i = 0; i < count - 1; i++)
                {
                    var step = (run[i + 1].X - run[i].X) / 3;
                    context.BezierTo(new Point(run[i].X + step, run[i].Y + tangents[i] * step),
                        new Point(run[i + 1].X - step, run[i + 1].Y - tangents[i + 1] * step), run[i + 1], true, true);
                }
            }
        }

        private void ShowReading(double mouseX)
        {
            var width = chartArea?.ActualWidth ?? 0;
            var height = chartArea?.ActualHeight ?? 0;
            if (shownMetric < 0 || hoverLine == null || hoverCard == null || width <= 0 || pointX.Length != points.Count)
            {
                return;
            }

            var line1 = ActivityMetrics.Values(points, shownMetric, 0);
            var line2 = ActivityMetrics.Values(points, shownMetric, 1);
            var line3 = ActivityMetrics.Values(points, shownMetric, 2);
            var nearest = -1;
            for (var i = 0; i < points.Count; i++)
            {
                if ((line1[i] > 0 || line2[i] > 0 || line3[i] > 0)
                    && (nearest < 0 || Math.Abs(pointX[i] * width - mouseX) < Math.Abs(pointX[nearest] * width - mouseX)))
                {
                    nearest = i;
                }
            }

            if (nearest < 0)
            {
                HideReading();
                return;
            }

            var x = pointX[nearest] * width;
            hoverLine.Margin = new Thickness(Math.Round(x), 0, 0, 0);
            hoverLine.Visibility = Visibility.Visible;
            PlaceDot(hoverDot, x, line1[nearest], height);
            PlaceDot(hoverDot2, x, line2[nearest], height);
            PlaceDot(hoverDot3, x, line3[nearest], height);
            var data = session?.Data;
            var time = points[nearest].Time ?? data?.Start.AddSeconds(data.Seconds * pointX[nearest]);
            if (hoverTime != null)
            {
                hoverTime.Text = time?.ToString("t", CultureInfo.CurrentCulture) ?? string.Empty;
            }

            if (hoverValues != null)
            {
                hoverValues.Text = ActivityMetrics.Reading(shownMetric, 0, line1[nearest], ramGb)
                    + (line2.Any(a => a > 0) ? "\n" + ActivityMetrics.Reading(shownMetric, 1, line2[nearest]) : string.Empty)
                    + (line3.Any(a => a > 0) ? "\n" + ActivityMetrics.Reading(shownMetric, 2, line3[nearest]) : string.Empty);
            }

            hoverCard.Margin = new Thickness(0);
            hoverCard.Visibility = Visibility.Visible;
            hoverCard.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var cardWidth = hoverCard.DesiredSize.Width;
            var left = x + 12 + cardWidth <= width ? x + 12 : Math.Max(0, x - 12 - cardWidth);
            hoverCard.Margin = new Thickness(left, 0, 0, 0);
        }

        private void PlaceDot(FrameworkElement dot, double x, double value, double height)
        {
            if (dot == null)
            {
                return;
            }

            if (value <= 0)
            {
                dot.Visibility = Visibility.Collapsed;
                return;
            }

            var size = dot.Width > 0 ? dot.Width : 8;
            dot.Margin = new Thickness(x - size / 2, ValueY(value, height) - size / 2, 0, 0);
            dot.Visibility = Visibility.Visible;
        }

        private void HideReading()
        {
            foreach (var element in new[] { hoverLine, hoverDot, hoverDot2, hoverDot3, hoverCard })
            {
                if (element != null)
                {
                    element.Visibility = Visibility.Collapsed;
                }
            }
        }
    }
}
