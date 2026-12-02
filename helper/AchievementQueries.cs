using Playnite.SDK;
using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace Fluent11Helper
{
    // Narrow reads through Playnite Achievements' own query API, so its summary rules (hidden games, excluded achievements) still apply.
    // Its theme lists and library summary always cover every achievement in the library, which takes seconds on big libraries.
    internal static class AchievementQueries
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const string QueryType = "PlayniteAchievements.Services.Database.AchievementQuery";
        private const string SortType = "PlayniteAchievements.Services.Database.AchievementSort";
        private const string BuilderType = "PlayniteAchievements.Services.ThemeIntegration.LibraryRuntimeStateBuilder";

        public static object Service(IPlayniteAPI api)
        {
            return Reflect.GetMember(AchievementsPage.FindPlayniteAchievements(api), "AchievementDataService");
        }

        public static object Unlocked(object service)
        {
            return Call(Call(service, "SummaryQuery"), "WhereUnlocked", (bool?)true);
        }

        public static object UnlockedBetween(object service, DateTime? from, DateTime? to)
        {
            return Call(Unlocked(service), "WhereUnlockedBetween", from, to);
        }

        public static object RarestUnlocked(object service, int count)
        {
            var sort = Enum.Parse(service.GetType().Assembly.GetType(SortType, true), "Rarity");
            return Call(Call(Unlocked(service), "OrderBy", sort, false), "Page", count, 0);
        }

        public static IEnumerable Read(object service, object query)
        {
            return Call(service, "ReadRows", query) as IEnumerable;
        }

        // Turns rows into the achievement items Playnite Achievements gives themes.
        public static IEnumerable Details(IPlayniteAPI api, object service, IEnumerable rows)
        {
            return FindDetails(service.GetType().Assembly).Invoke(null, new object[] { rows, api, null }) as IEnumerable;
        }

        public static bool IsAvailable(object service)
        {
            var assembly = service?.GetType().Assembly;
            var query = assembly?.GetType(QueryType);
            var sort = assembly?.GetType(SortType);
            return query != null && sort != null && Enum.GetNames(sort).Contains("Rarity") && FindDetails(assembly) != null
                && new[] { "WhereUnlocked", "WhereUnlockedBetween", "OrderBy", "Page" }.All(a => query.GetMethod(a, Any) != null)
                && new[] { "SummaryQuery", "ReadRows" }.All(a => service.GetType().GetMethod(a, Any) != null);
        }

        private static MethodInfo FindDetails(Assembly assembly)
        {
            return assembly.GetType(BuilderType)?.GetMethods(Any).FirstOrDefault(a => a.Name == "Details" && a.GetParameters().Length == 3);
        }

        private static object Call(object target, string method, params object[] args)
        {
            return target.GetType().GetMethod(method, Any).Invoke(target, args);
        }
    }
}
