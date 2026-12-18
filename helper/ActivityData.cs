using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Fluent11Helper
{
    internal static class ActivityData
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string AssemblyName = "GameActivity";
        private const string DataFolder = "GameActivity";
        private static readonly object cacheLock = new object();
        private static readonly Dictionary<string, KeyValuePair<DateTime, ActivityGameData>> cache =
            new Dictionary<string, KeyValuePair<DateTime, ActivityGameData>>(StringComparer.OrdinalIgnoreCase);
        private const string HideHiddenSetting = "HideHiddenGames";
        private static readonly object detailsLock = new object();
        private static string detailsPath;
        private static DateTime detailsChanged;
        private static GameActivityFile detailsFile;
        private static readonly object configurationsLock = new object();
        private static string configurationsPath;
        private static DateTime configurationsTime;
        private static List<GameActivityConfiguration> configurations;

        public static bool HideHiddenGames(IPlayniteAPI api)
        {
            try
            {
                var settings = AddonSidebarEntry.GetSettings(FindPlugin(api));
                return settings?.GetType().GetProperty(HideHiddenSetting)?.GetValue(settings) as bool? ?? true;
            }
            catch (Exception e)
            {
                logger.Warn(e, "Fluent 11: could not read GameActivity's hidden games setting.");
                return true;
            }
        }

        public static void SetHideHiddenGames(IPlayniteAPI api, bool hide)
        {
            try
            {
                var plugin = FindPlugin(api);
                var settings = AddonSidebarEntry.GetSettings(plugin);
                var property = settings?.GetType().GetProperty(HideHiddenSetting);
                if (property == null)
                {
                    logger.Warn("Fluent 11: GameActivity's hidden games setting not found, left unchanged.");
                    return;
                }

                property.SetValue(settings, hide);
                AddonSidebarEntry.Save(plugin, settings);
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to change GameActivity's hidden games setting.");
            }
        }

        public static ulong IgnoreSessionSeconds(IPlayniteAPI api)
        {
            try
            {
                var settings = AddonSidebarEntry.GetSettings(FindPlugin(api));
                var type = settings?.GetType();
                if (type?.GetProperty("IgnoreSession")?.GetValue(settings) as bool? == true
                    && type.GetProperty("IgnoreSessionTime")?.GetValue(settings) is int seconds && seconds > 0)
                {
                    return (ulong)seconds;
                }
            }
            catch (Exception e)
            {
                logger.Warn(e, "Fluent 11: could not read GameActivity's short session setting.");
            }

            return 0;
        }

        public static Plugin FindPlugin(IPlayniteAPI api)
        {
            return api.Addons.Plugins.FirstOrDefault(a => a.GetType().Assembly.GetName().Name == AssemblyName);
        }

        public static bool IsInstalled(IPlayniteAPI api)
        {
            return FindPlugin(api) != null;
        }

        public static string FindFolder(IPlayniteAPI api)
        {
            var plugin = FindPlugin(api);
            return plugin != null ? Path.Combine(plugin.GetPluginUserDataPath(), DataFolder) : null;
        }

        public static List<ActivityGameData> ReadAll(string folder)
        {
            var games = new List<ActivityGameData>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return games;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
            {
                seen.Add(file);
                var game = Read(file);
                if (game != null && game.Sessions.Count > 0)
                {
                    games.Add(game);
                }
            }

            lock (cacheLock)
            {
                foreach (var stale in cache.Keys.Where(a => !seen.Contains(a)).ToList())
                {
                    cache.Remove(stale);
                }
            }

            return games;
        }

        public static ActivityGameData ReadGame(string folder, Guid gameId)
        {
            if (string.IsNullOrEmpty(folder))
            {
                return null;
            }

            var path = Path.Combine(folder, gameId.ToString() + ".json");
            var game = File.Exists(path) ? Read(path) : null;
            return game != null && game.GameId == gameId && game.Sessions.Count > 0 ? game : null;
        }

        private static ActivityGameData Read(string path)
        {
            bool cached;
            KeyValuePair<DateTime, ActivityGameData> entry;
            lock (cacheLock)
            {
                cached = cache.TryGetValue(path, out entry);
            }

            try
            {
                var changed = File.GetLastWriteTimeUtc(path);
                if (cached && entry.Key == changed)
                {
                    return entry.Value;
                }

                var game = Summarize(Serialization.FromJsonFile<GameActivityFile>(path), path);
                lock (cacheLock)
                {
                    cache[path] = new KeyValuePair<DateTime, ActivityGameData>(changed, game);
                }

                return game;
            }
            catch (Exception e)
            {
                logger.Warn("Fluent 11: skipped GameActivity file " + Path.GetFileName(path) + ": " + e.Message);
                return cached ? entry.Value : null;
            }
        }

        public static void ReadHardware(string sessionFile, int configurationId, out double ramGb, out string hardware)
        {
            ramGb = 0;
            hardware = string.Empty;
            try
            {
                var dataPath = Path.GetDirectoryName(Path.GetDirectoryName(sessionFile) ?? string.Empty);
                if (configurationId < 0 || string.IsNullOrEmpty(dataPath))
                {
                    return;
                }

                var path = Path.Combine(dataPath, "Configurations.json");
                if (!File.Exists(path))
                {
                    return;
                }

                lock (configurationsLock)
                {
                    var changed = File.GetLastWriteTimeUtc(path);
                    if (configurations == null || path != configurationsPath || changed != configurationsTime)
                    {
                        configurations = Serialization.FromJsonFile<List<GameActivityConfiguration>>(path) ?? new List<GameActivityConfiguration>();
                        configurationsPath = path;
                        configurationsTime = changed;
                    }

                    var configuration = configurationId < configurations.Count ? configurations[configurationId] : null;
                    if (configuration != null)
                    {
                        ramGb = configuration.Ram / (1024.0 * 1024 * 1024);
                        var parts = new List<string> { ShortCpu(configuration.Cpu) };
                        parts.Add(ShortGpu(configuration.GpuName));
                        if (ramGb > 0)
                        {
                            parts.Add(Math.Round(ramGb).ToString("N0", CultureInfo.CurrentCulture) + " GB");
                        }

                        hardware = string.Join(" · ", parts.Where(a => !string.IsNullOrEmpty(a)));
                    }
                }
            }
            catch (Exception e)
            {
                logger.Warn(e, "Fluent 11: failed to read GameActivity configurations.");
                ramGb = 0;
                hardware = string.Empty;
            }
        }

        private static string ShortCpu(string name)
        {
            var text = Clean(name);
            text = Regex.Replace(text, "^\\d+(th|st|nd|rd) Gen\\s+", string.Empty);
            text = Regex.Replace(text, "\\s+\\d+-Core Processor$|\\s+Processor$|\\s+CPU\\s*@.*$", string.Empty);
            foreach (var prefix in new[] { "Intel Core Ultra ", "Intel Core ", "AMD " })
            {
                if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    text = (prefix == "Intel Core Ultra " ? "Core Ultra " : string.Empty) + text.Substring(prefix.Length);
                    break;
                }
            }

            return text.Trim();
        }

        private static string ShortGpu(string name)
        {
            var text = Clean(name);
            foreach (var prefix in new[] { "NVIDIA GeForce ", "NVIDIA ", "AMD Radeon ", "AMD ", "Intel(R) ", "Intel " })
            {
                if (text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return text.Substring(prefix.Length).Trim();
                }
            }

            return text;
        }

        private static string Clean(string name)
        {
            return Regex.Replace((name ?? string.Empty).Replace("(R)", string.Empty).Replace("(TM)", string.Empty).Replace("(tm)", string.Empty), "\\s+", " ").Trim();
        }

        public static List<ActivityPoint> ReadDetails(string path, int index)
        {
            try
            {
                var changed = File.GetLastWriteTimeUtc(path);
                GameActivityFile file;
                lock (detailsLock)
                {
                    if (!string.Equals(detailsPath, path, StringComparison.OrdinalIgnoreCase) || detailsChanged != changed)
                    {
                        detailsFile = Serialization.FromJsonFile<GameActivityFile>(path);
                        detailsPath = path;
                        detailsChanged = changed;
                    }

                    file = detailsFile;
                }

                var details = (file?.Items == null || index < 0 || index >= file.Items.Count ? null : file.Items[index]?.Details) ?? new List<GameActivityDetail>();
                return details.Where(a => a != null).Select(a => new ActivityPoint
                {
                    Time = a.datelog == default(DateTime) ? (DateTime?)null : ToLocal(a.datelog),
                    Fps = a.fps,
                    FpsLow = a.fps1l,
                    FpsLow01 = a.fps01l,
                    Cpu = a.cpu,
                    Gpu = a.gpu,
                    Ram = a.ram,
                    CpuTemp = a.cpuT,
                    GpuTemp = a.gpuT,
                    CpuPower = a.cpuP,
                    GpuPower = a.gpuP
                }).ToList();
            }
            catch (Exception e)
            {
                logger.Warn("Fluent 11: could not read GameActivity session details from " + Path.GetFileName(path) + ": " + e.Message);
                return new List<ActivityPoint>();
            }
        }

        private static ActivityGameData Summarize(GameActivityFile file, string path)
        {
            if (file == null || file.Id == Guid.Empty)
            {
                return null;
            }

            var game = new ActivityGameData { GameId = file.Id, Name = file.Name };
            var items = file.Items ?? new List<GameActivityItem>();
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item == null || item.DateSession == default(DateTime))
                {
                    continue;
                }

                var details = item.Details ?? new List<GameActivityDetail>();
                game.Sessions.Add(new ActivitySessionData
                {
                    Path = path,
                    Index = i,
                    ConfigurationId = item.IdConfiguration,
                    SourceId = item.SourceID,
                    PlatformIds = item.PlatformIDs,
                    Start = ToLocal(item.DateSession),
                    Seconds = item.ElapsedSeconds,
                    AvgFps = Average(details.Select(a => a.fps)),
                    AvgFpsLow = Average(details.Select(a => a.fps1l)),
                    MaxCpuTemp = Max(details.Select(a => a.cpuT)),
                    MaxGpuTemp = Max(details.Select(a => a.gpuT))
                });
            }

            return game;
        }

        private static DateTime ToLocal(DateTime time)
        {
            return time.Kind == DateTimeKind.Local ? time : DateTime.SpecifyKind(time, DateTimeKind.Utc).ToLocalTime();
        }

        private static double Average(IEnumerable<double> values)
        {
            var recorded = values.Where(a => a > 0).ToList();
            return recorded.Count == 0 ? 0 : recorded.Average();
        }

        private static double Max(IEnumerable<double> values)
        {
            var recorded = values.Where(a => a > 0).ToList();
            return recorded.Count == 0 ? 0 : recorded.Max();
        }

        public static bool FormatReadable(string folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            {
                return true;
            }

            foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
            {
                var file = Serialization.FromJsonFile<GameActivityFile>(path);
                if (file != null && file.Items?.Count > 0)
                {
                    return file.Id != Guid.Empty && file.Items.Any(a => a.DateSession != default(DateTime) && a.ElapsedSeconds != 0);
                }
            }

            return true;
        }

        public class GameActivityFile
        {
            public Guid Id { get; set; }
            public string Name { get; set; }
            public List<GameActivityItem> Items { get; set; }
        }

        public class GameActivityItem
        {
            public DateTime DateSession { get; set; }
            public ulong ElapsedSeconds { get; set; }
            public int IdConfiguration { get; set; } = -1;
            public Guid SourceID { get; set; }
            public List<Guid> PlatformIDs { get; set; }
            public List<GameActivityDetail> Details { get; set; }
        }

        public class GameActivityConfiguration
        {
            public string Cpu { get; set; }
            public string GpuName { get; set; }
            public double Ram { get; set; }
        }

        public class GameActivityDetail
        {
            public DateTime datelog { get; set; }
            public double fps { get; set; }
            public double fps1l { get; set; }
            public double fps01l { get; set; }
            public double cpu { get; set; }
            public double gpu { get; set; }
            public double ram { get; set; }
            public double cpuT { get; set; }
            public double gpuT { get; set; }
            public double cpuP { get; set; }
            public double gpuP { get; set; }
        }
    }
}
