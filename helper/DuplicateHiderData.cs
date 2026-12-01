using Playnite.SDK;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Linq;

namespace Fluent11Helper
{
    internal static class DuplicateHiderData
    {
        public static Plugin FindPlugin(IPlayniteAPI api)
        {
            return api.Addons.Plugins.FirstOrDefault(a => a.GetType().Assembly.GetName().Name == "DuplicateHider");
        }

        public static bool IsInstalled(IPlayniteAPI api)
        {
            return FindPlugin(api) != null;
        }

        public static object FindSettings(Plugin plugin)
        {
            return Reflect.GetMember(plugin, "settings") ?? Reflect.GetMember(plugin, "Settings");
        }

        public static Guid? HiddenTagId(IPlayniteAPI api)
        {
            try
            {
                var plugin = FindPlugin(api);
                if (plugin != null && Reflect.GetMember(FindSettings(plugin), "HiddenTagId") is Guid id && id != Guid.Empty)
                {
                    return id;
                }
            }
            catch
            {
            }

            return null;
        }

        public static bool IsIncluded(Game game, Guid? hiddenTag, bool includeHidden, bool includeDuplicates)
        {
            if (game == null || !game.Hidden)
            {
                return true;
            }

            return IsHiddenCopy(game, hiddenTag) ? includeDuplicates : includeHidden;
        }

        public static bool IsHiddenCopy(Game game, Guid? hiddenTag)
        {
            return hiddenTag.HasValue && game != null && game.Hidden && (game.TagIds?.Contains(hiddenTag.Value) ?? false);
        }
    }
}
