using Playnite.SDK;
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Threading;

namespace Fluent11Helper
{
    internal static class FlyoutWindow
    {
        public static Window Create(IPlayniteAPI api, string title, object content, object dataContext, double width, double? height, Func<bool> busy = null)
        {
            var window = api.Dialogs.CreateWindow(new WindowCreationOptions
            {
                ShowCloseButton = true,
                ShowMaximizeButton = false,
                ShowMinimizeButton = false
            });
            window.Title = title;
            SeamlessWindow.Apply(window);
            window.Width = width;
            window.MinWidth = width;
            window.MaxWidth = width;
            if (height.HasValue)
            {
                window.Height = height.Value;
            }
            else
            {
                window.SizeToContent = SizeToContent.Height;
            }

            window.ResizeMode = ResizeMode.NoResize;
            window.SourceInitialized += (s, e) =>
            {
                if (WindowChrome.GetWindowChrome(window) is WindowChrome chrome)
                {
                    var fixedChrome = (WindowChrome)chrome.Clone();
                    fixedChrome.ResizeBorderThickness = new Thickness(0);
                    WindowChrome.SetWindowChrome(window, fixedChrome);
                }
            };
            window.Owner = api.Dialogs.GetCurrentAppWindow();
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.Language = XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag);
            window.Content = content;
            CoverFormat.Apply(window);
            window.DataContext = dataContext;

            var closing = false;
            window.Closing += (s, e) => closing = true;
            window.Deactivated += (s, e) => window.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (busy?.Invoke() != true && !closing && !window.IsActive)
                {
                    window.Close();
                }
            }), DispatcherPriority.Background);
            var owner = window.Owner;
            if (owner != null)
            {
                var swallowUp = false;
                MouseButtonEventHandler down = (s, e) =>
                {
                    if (closing)
                    {
                        return;
                    }

                    swallowUp = true;
                    e.Handled = true;
                    window.Close();
                };
                MouseButtonEventHandler up = null;
                MouseButtonEventHandler reset = null;
                up = (s, e) =>
                {
                    if (!swallowUp)
                    {
                        return;
                    }

                    swallowUp = false;
                    e.Handled = true;
                    owner.PreviewMouseUp -= up;
                    owner.PreviewMouseDown -= reset;
                };
                reset = (s, e) =>
                {
                    owner.PreviewMouseUp -= up;
                    owner.PreviewMouseDown -= reset;
                };
                owner.PreviewMouseDown += down;
                owner.PreviewMouseUp += up;
                window.Closed += (s, e) =>
                {
                    owner.PreviewMouseDown -= down;
                    if (swallowUp)
                    {
                        owner.PreviewMouseDown += reset;
                    }
                    else
                    {
                        owner.PreviewMouseUp -= up;
                    }
                };
            }

            window.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape && !closing)
                {
                    window.Close();
                    e.Handled = true;
                }
            };
            return window;
        }
    }
}
