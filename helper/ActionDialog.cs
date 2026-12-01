using Playnite.SDK;
using System;
using System.Collections;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace Fluent11Helper
{
    internal static class ActionDialog
    {
        private static readonly ILogger logger = LogManager.GetLogger();
        public const string WindowType = "ActionSelectionWindow";

        private const string ListXaml = "\n" +
            "<ItemsControl xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'\n" +
            "              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'\n" +
            "              Focusable='False' KeyboardNavigation.DirectionalNavigation='Cycle' Margin='24,0,24,20'>\n" +
            "    <ItemsControl.Template>\n" +
            "        <ControlTemplate TargetType='ItemsControl'>\n" +
            "            <Border Background='{DynamicResource SurfaceCardBrush}' BorderBrush='{DynamicResource CardStrokeBrush}'\n" +
            "                    BorderThickness='1' CornerRadius='{DynamicResource CardCornerRadius}' Padding='4'>\n" +
            "                <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled' Focusable='False'>\n" +
            "                    <ItemsPresenter />\n" +
            "                </ScrollViewer>\n" +
            "            </Border>\n" +
            "        </ControlTemplate>\n" +
            "    </ItemsControl.Template>\n" +
            "    <ItemsControl.ItemTemplate>\n" +
            "        <DataTemplate>\n" +
            "            <StackPanel>\n" +
            "                <!-- Trennlinie über jeder Zeile außer der ersten -->\n" +
            "                <Border x:Name='Divider' Height='1' Margin='10,0' Background='{DynamicResource CardStrokeBrush}' />\n" +
            "                <Button Command='{Binding DataContext.PlaySpecificCommand, RelativeSource={RelativeSource AncestorType=Window}}'\n" +
            "                    CommandParameter='{Binding Item}' OverridesDefaultStyle='True'\n" +
            "                    FocusVisualStyle='{DynamicResource FluentFocusVisual}'>\n" +
            "                <Button.Template>\n" +
            "                    <ControlTemplate TargetType='Button'>\n" +
            "                        <Grid MinHeight='44'>\n" +
            "                            <Border x:Name='Overlay' Background='Transparent' CornerRadius='{DynamicResource ControlCornerRadius}' />\n" +
            "                            <DockPanel Margin='10,8'>\n" +
            "                                <TextBlock Text='{Binding Tag, RelativeSource={RelativeSource AncestorType=ItemsControl}}' Width='20'\n" +
            "                                           FontFamily='{DynamicResource FluentIconFont}' FontSize='16' Foreground='{DynamicResource AccentBrush}'\n" +
            "                                           TextAlignment='Center' VerticalAlignment='Center' />\n" +
            "                                <TextBlock Text='{Binding Item.Name}' Margin='12,0,0,0' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'\n" +
            "                                           FontFamily='{DynamicResource FontFamily}' FontSize='{DynamicResource FontSize}'\n" +
            "                                           Foreground='{DynamicResource TextBrush}' />\n" +
            "                            </DockPanel>\n" +
            "                        </Grid>\n" +
            "                        <ControlTemplate.Triggers>\n" +
            "                            <Trigger Property='IsMouseOver' Value='True'>\n" +
            "                                <Setter TargetName='Overlay' Property='Background' Value='{DynamicResource SubtleHoverBrush}' />\n" +
            "                            </Trigger>\n" +
            "                            <Trigger Property='IsPressed' Value='True'>\n" +
            "                                <Setter TargetName='Overlay' Property='Background' Value='{DynamicResource SubtlePressedBrush}' />\n" +
            "                            </Trigger>\n" +
            "                        </ControlTemplate.Triggers>\n" +
            "                    </ControlTemplate>\n" +
            "                </Button.Template>\n" +
            "            </Button>\n" +
            "            </StackPanel>\n" +
            "            <DataTemplate.Triggers>\n" +
            "                <DataTrigger Binding='{Binding RelativeSource={RelativeSource PreviousData}}' Value='{x:Null}'>\n" +
            "                    <Setter TargetName='Divider' Property='Visibility' Value='Collapsed' />\n" +
            "                </DataTrigger>\n" +
            "            </DataTemplate.Triggers>\n" +
            "        </DataTemplate>\n" +
            "    </ItemsControl.ItemTemplate>\n" +
            "</ItemsControl>";

        public static void Apply(Window window)
        {
            if (window.GetType().Name != WindowType)
            {
                return;
            }

            try
            {
                var model = window.DataContext;
                var actions = Reflect.GetMember(model, "Actions") as IEnumerable;
                var cancelCommand = Reflect.GetMember(model, "CancelCommand") as ICommand;
                var first = actions?.Cast<object>().Select(a => Reflect.GetMember(a, "Item")).FirstOrDefault(a => a != null);
                if (first == null || cancelCommand == null || !(Reflect.GetMember(model, "PlaySpecificCommand") is ICommand))
                {
                    logger.Warn("Fluent 11: action selection window kept as is, members not found.");
                    return;
                }

                var title = new TextBlock
                {
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(24, 24, 24, 16)
                };
                title.SetResourceReference(TextBlock.TextProperty, "LOCSelectActionTitle");
                title.SetResourceReference(TextBlock.FontSizeProperty, "FontSizeLarger");
                title.SetResourceReference(TextBlock.FontFamilyProperty, "FontFamily");
                title.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

                var kind = first.GetType().Name;
                var list = (ItemsControl)XamlReader.Parse(ListXaml);
                list.Tag = kind.Contains("Uninstall") ? "\uE74D" : kind.Contains("Install") ? "\uE896" : "\uF5B0";
                list.ItemsSource = actions;

                var cancel = new Button
                {
                    Command = cancelCommand,
                    MinWidth = 120,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                cancel.SetResourceReference(ContentControl.ContentProperty, "LOCCancelLabel");
                var footer = new Border
                {
                    Padding = new Thickness(24, 20, 24, 20),
                    BorderThickness = new Thickness(0, 1, 0, 0),
                    Child = cancel
                };
                footer.SetResourceReference(Border.BackgroundProperty, "DialogFooterBrush");
                footer.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeBrush");

                var root = new DockPanel { LastChildFill = true };
                DockPanel.SetDock(title, Dock.Top);
                DockPanel.SetDock(footer, Dock.Bottom);
                root.Children.Add(title);
                root.Children.Add(footer);
                root.Children.Add(list);

                window.Content = null;
                window.Content = root;
                window.MinWidth = 400;
                window.MaxWidth = 560;
                window.SizeToContent = SizeToContent.WidthAndHeight;
                SeamlessWindow.Apply(window);
                list.Dispatcher.BeginInvoke(new Action(() =>
                {
                    var container = list.ItemContainerGenerator.ContainerFromIndex(0);
                    if (container != null)
                    {
                        FindButton(container)?.Focus();
                    }
                }), DispatcherPriority.Loaded);
            }
            catch (Exception e)
            {
                logger.Error(e, "Fluent 11: failed to restyle action selection window.");
            }
        }

        private static Button FindButton(DependencyObject parent)
        {
            if (parent is Button button)
            {
                return button;
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var found = FindButton(VisualTreeHelper.GetChild(parent, i));
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
