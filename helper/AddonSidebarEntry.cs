using Playnite.SDK;
using Playnite.SDK.Plugins;
using System;
using System.Reflection;

namespace Fluent11Helper
{
    internal static class AddonSidebarEntry
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        private const string SettingName = "EnableIntegrationButtonSide";

        public static bool? Get(Plugin plugin)
        {
            try
            {
                var settings = GetSettings(plugin);
                return settings?.GetType().GetProperty(SettingName)?.GetValue(settings) as bool?;
            }
            catch (Exception e)
            {
                logger.Warn(e, "Fluent 11: could not read the sidebar setting of " + plugin?.GetType().Assembly.GetName().Name + ".");
                return null;
            }
        }

        public static void Set(Plugin plugin, bool show)
        {
            try
            {
                var settings = GetSettings(plugin);
                var property = settings?.GetType().GetProperty(SettingName);
                if (property == null)
                {
                    logger.Warn("Fluent 11: sidebar setting of " + plugin?.GetType().Assembly.GetName().Name + " not found, left unchanged.");
                    return;
                }

                property.SetValue(settings, show);
                if (Reflect.GetMember(plugin, "SidebarItem") is SidebarItem item)
                {
                    item.Visible = show;
                }

                Save(plugin, settings);
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to change the sidebar setting of " + plugin?.GetType().Assembly.GetName().Name + ".");
            }
        }

        internal static void Save(Plugin plugin, object settings)
        {
            typeof(Plugin).GetMethod(nameof(Plugin.SavePluginSettings), BindingFlags.Public | BindingFlags.Instance)
                ?.MakeGenericMethod(settings.GetType()).Invoke(plugin, new[] { settings });
        }

        internal static object GetSettings(Plugin plugin)
        {
            return plugin != null ? Reflect.GetMember(Reflect.GetMember(plugin, "PluginSettingsViewModel"), "Settings") : null;
        }
    }
}
