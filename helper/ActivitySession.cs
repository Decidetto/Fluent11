using Playnite.SDK;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;

namespace Fluent11Helper
{
    public sealed class ActivitySession : INotifyPropertyChanged
    {
        private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
        private bool isSelected;
        private static readonly HashSet<string> PcPlatforms = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PC", "PC (Windows)", "PC (Mac)", "PC (Linux)"
        };

        internal ActivitySessionData Data { get; }
        public string DateText { get; }
        public string SourceText { get; }
        public string DurationText { get; }
        public string FpsText { get; }
        public string FpsLowText { get; }
        public string CpuTempText { get; }
        public string GpuTempText { get; }
        public string StartText { get; }
        public string EndText { get; }

        public bool IsSelected
        {
            get { return isSelected; }
            set
            {
                if (isSelected != value)
                {
                    isSelected = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        internal ActivitySession(ActivitySessionData data)
        {
            Data = data;
            StartText = data.Start.ToString("t", CultureInfo.CurrentCulture);
            EndText = data.Start.AddSeconds(data.Seconds).ToString("t", CultureInfo.CurrentCulture);
            DateText = data.Start.ToString("ddd, MMM d", English) + ", " + data.Start.ToString("t", CultureInfo.CurrentCulture);
            SourceText = data.SourceName ?? SourceNameOf(data);
            DurationText = GameText.Time(data.Seconds);
            FpsText = Number(data.AvgFps, string.Empty);
            FpsLowText = Number(data.AvgFpsLow, string.Empty);
            CpuTempText = Number(data.MaxCpuTemp, " °C");
            GpuTempText = Number(data.MaxGpuTemp, " °C");
        }

        private static string Number(double value, string unit)
        {
            return value > 0 ? Math.Round(value).ToString("N0", CultureInfo.CurrentCulture) + unit : "–";
        }

        internal static string SourceNameOf(ActivitySessionData data)
        {
            try
            {
                var database = API.Instance?.Database;
                if (database == null)
                {
                    return "Playnite";
                }

                if (data.SourceId != Guid.Empty)
                {
                    return database.Sources.Get(data.SourceId)?.Name ?? "Playnite";
                }

                foreach (var id in data.PlatformIds ?? new List<Guid>())
                {
                    var platform = id == Guid.Empty ? null : database.Platforms.Get(id);
                    if (platform != null)
                    {
                        var name = platform.Name ?? string.Empty;
                        return PcPlatforms.Contains(name) ? "Playnite" : name;
                    }
                }
            }
            catch
            {
            }

            return "Playnite";
        }
    }
}
