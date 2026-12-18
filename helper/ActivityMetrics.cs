using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Fluent11Helper
{
    internal static class ActivityMetrics
    {
        public const int Count = 6;

        private static readonly string[][] Names =
        {
            new[] { "FPS", "1% low", "0.1% low" },
            new[] { "CPU", null, null },
            new[] { "GPU", null, null },
            new[] { "RAM", null, null },
            new[] { "CPU", "GPU", null },
            new[] { "CPU", "GPU", null }
        };

        private static readonly string[] Units = { string.Empty, " %", " %", " %", " °C", " W" };

        public static List<double> Values(List<ActivityPoint> points, int metric, int line)
        {
            Func<ActivityPoint, double> value;
            switch (metric * 3 + line)
            {
                case 0: value = a => a.Fps; break;
                case 1: value = a => a.FpsLow; break;
                case 2: value = a => a.FpsLow01; break;
                case 3: value = a => a.Cpu; break;
                case 6: value = a => a.Gpu; break;
                case 9: value = a => a.Ram; break;
                case 12: value = a => a.CpuTemp; break;
                case 13: value = a => a.GpuTemp; break;
                case 15: value = a => a.CpuPower; break;
                case 16: value = a => a.GpuPower; break;
                default: value = a => 0; break;
            }

            return points.Select(value).ToList();
        }

        public static bool HasValues(List<ActivityPoint> points, int metric)
        {
            return Enumerable.Range(0, 3).Any(line => Values(points, metric, line).Any(a => a > 0));
        }

        public static string Legend(int metric, int line, List<double> values, double ramGb = 0)
        {
            var name = Names[metric][line];
            var recorded = values.Where(a => a > 0).ToList();
            if (recorded.Count == 0)
            {
                return name + "  –";
            }

            var average = recorded.Average();
            var showRam = metric == 3 && ramGb > 0;
            return name + "  Ø " + Format(metric, average) + (showRam ? " (" + Gigabytes(average, ramGb) + ")" : string.Empty)
                + " · min " + Format(metric, recorded.Min()) + " · max " + Format(metric, recorded.Max())
                + (showRam ? " · of " + Math.Round(ramGb).ToString("N0", CultureInfo.CurrentCulture) + " GB" : string.Empty);
        }

        public static string Reading(int metric, int line, double value, double ramGb = 0)
        {
            if (value <= 0)
            {
                return Names[metric][line] + "  –";
            }

            return Names[metric][line] + "  " + Format(metric, value) + (metric == 3 && ramGb > 0 ? " · " + Gigabytes(value, ramGb) : string.Empty);
        }

        private static string Gigabytes(double percent, double ramGb)
        {
            return (percent / 100 * ramGb).ToString("N1", CultureInfo.CurrentCulture) + " GB";
        }

        public static string Format(int metric, double value)
        {
            return Math.Round(value).ToString("N0", CultureInfo.CurrentCulture) + Units[metric];
        }

        public static void Scale(int metric, IEnumerable<double> values, out double bottom, out double top)
        {
            if (metric >= 1 && metric <= 3)
            {
                bottom = 0;
                top = 100;
                return;
            }

            var recorded = values.Where(a => a > 0).ToList();
            if (recorded.Count == 0)
            {
                bottom = 0;
                top = 10;
                return;
            }

            var min = recorded.Min();
            var max = recorded.Max();
            var padding = Math.Max((max - min) * 0.1, 1);
            var step = max + padding > 150 ? 10 : 5;
            top = Math.Ceiling((max + padding) / step) * step;
            bottom = Math.Max(0, Math.Min(Math.Floor((min - padding) / step), Math.Floor(top / 2 / step)) * step);
            if (Math.Round((top - bottom) / step) % 2 == 1)
            {
                top += step;
            }
        }
    }
}
