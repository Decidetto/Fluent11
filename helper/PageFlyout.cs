using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Fluent11Helper
{
    internal class PageFlyout
    {
        private readonly Popup popup;
        private Window window;
        private ScrollViewer scroller;
        private FrameworkElement tipOwner;

        public PageFlyout(Popup popup, CustomPopupPlacementCallback placement = null)
        {
            this.popup = popup;
            popup.Closed += (s, e) => Detach();
            popup.Placement = PlacementMode.Custom;
            popup.CustomPopupPlacementCallback = placement ?? ((popupSize, targetSize, offset) =>
            {
                var scale = popup.PlacementTarget is Visual target ? VisualTreeHelper.GetDpi(target).DpiScaleY : 1.0;
                var gap = popup.AllowsTransparency ? 0 : 4 * scale;
                var x = (targetSize.Width - popupSize.Width) / 2;
                return new[]
                {
                    new CustomPopupPlacement(new Point(x, targetSize.Height + gap), PopupPrimaryAxis.Horizontal),
                    new CustomPopupPlacement(new Point(x, -popupSize.Height - gap), PopupPrimaryAxis.Horizontal)
                };
            });
            var child = popup.Child;
            if (child == null)
            {
                return;
            }

            child.AddHandler(FrameworkElement.ToolTipOpeningEvent, new ToolTipEventHandler((s, e) => tipOwner = e.Source as FrameworkElement), true);
            child.AddHandler(UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler((s, e) => CloseTip()), true);
            child.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((s, e) =>
            {
                if (e.VerticalChange != 0)
                {
                    CloseTip();
                }
            }));
        }

        public bool IsOpenAt(UIElement target)
        {
            return popup.IsOpen && popup.PlacementTarget == target;
        }

        public void Open(FrameworkElement target, object content)
        {
            popup.IsOpen = false;
            popup.DataContext = content;
            popup.PlacementTarget = target;
            UpdateLook();
            AcrylicPopups.WatchPopup(popup);
            popup.IsOpen = true;
            Attach(target);
        }

        public void Close()
        {
            if (popup.IsOpen)
            {
                popup.IsOpen = false;
            }
        }

        private void UpdateLook()
        {
            if (!(popup.FindName("FlyoutShadow") is Border shadow) || !(popup.FindName("FlyoutCard") is Border card))
            {
                return;
            }

            if (!popup.AllowsTransparency)
            {
                shadow.Visibility = Visibility.Collapsed;
                card.Margin = new Thickness(0);
                card.SetResourceReference(Border.BorderBrushProperty, "PopupAcrylicBorderBrush");
                card.SetResourceReference(Border.BackgroundProperty, "PopupAcrylicBrush");
            }
            else
            {
                shadow.ClearValue(UIElement.VisibilityProperty);
                card.ClearValue(FrameworkElement.MarginProperty);
                card.ClearValue(Border.BorderBrushProperty);
                card.ClearValue(Border.BackgroundProperty);
            }
        }

        private void Attach(FrameworkElement target)
        {
            Detach();
            scroller = FindScroller(target);
            if (scroller != null)
            {
                scroller.ScrollChanged += OnScrollChanged;
            }

            window = Window.GetWindow(target);
            if (window != null)
            {
                window.PreviewMouseDown += OnWindowMouseDown;
                window.PreviewKeyDown += OnWindowKeyDown;
                window.Deactivated += OnWindowChanged;
                window.LocationChanged += OnWindowChanged;
                window.SizeChanged += OnWindowChanged;
            }
        }

        private void Detach()
        {
            if (scroller != null)
            {
                scroller.ScrollChanged -= OnScrollChanged;
                scroller = null;
            }

            if (window != null)
            {
                window.PreviewMouseDown -= OnWindowMouseDown;
                window.PreviewKeyDown -= OnWindowKeyDown;
                window.Deactivated -= OnWindowChanged;
                window.LocationChanged -= OnWindowChanged;
                window.SizeChanged -= OnWindowChanged;
                window = null;
            }
        }

        private void OnWindowMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (popup.Child?.IsMouseOver == true)
            {
                return;
            }

            if (popup.PlacementTarget?.IsMouseOver == true)
            {
                e.Handled = true;
            }

            Close();
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        private void OnWindowChanged(object sender, EventArgs e)
        {
            Close();
        }

        private void OnScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (e.OriginalSource == scroller
                && (e.VerticalChange != 0 || e.HorizontalChange != 0 || e.ViewportHeightChange != 0 || e.ViewportWidthChange != 0))
            {
                Close();
            }
        }

        private void CloseTip()
        {
            if (tipOwner == null)
            {
                return;
            }

            var tip = ToolTipService.GetToolTip(tipOwner);
            var toolTip = tip as ToolTip ?? (tip as FrameworkElement)?.Parent as ToolTip;
            if (toolTip != null && toolTip.IsOpen)
            {
                toolTip.IsOpen = false;
            }

            tipOwner = null;
        }

        private static ScrollViewer FindScroller(DependencyObject element)
        {
            for (var current = element is Visual ? VisualTreeHelper.GetParent(element) : null; current != null;
                current = current is Visual ? VisualTreeHelper.GetParent(current) : null)
            {
                if (current is ScrollViewer found)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
