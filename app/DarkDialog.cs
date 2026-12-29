using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace LiveDeck
{
    internal static class DarkDialog
    {
        public static bool Confirm(Window owner, string title, string message,
            string confirmText = "确认移除", string cancelText = "取消", bool isDanger = true)
        {
            bool result = false;
            var dlg = BuildWindow(owner, title, message, isDanger ? "!" : "?",
                isDanger ? Color.FromRgb(245, 158, 11) : Color.FromRgb(56, 189, 248),
                confirmText, cancelText,
                isDanger ? Color.FromRgb(220, 38, 38) : Color.FromRgb(16, 185, 129),
                isDanger ? Colors.White : Color.FromRgb(4, 21, 14),
                out Button btnOk, out Button btnCancel);

            btnOk.Click += (s, e) => { result = true; dlg.Close(); };
            btnCancel.Click += (s, e) => { result = false; dlg.Close(); };
            dlg.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { result = false; dlg.Close(); e.Handled = true; }
                else if (e.Key == Key.Enter && !isDanger) { result = true; dlg.Close(); e.Handled = true; }
            };

            dlg.ShowDialog();
            return result;
        }

        public static void Info(Window owner, string title, string message,
            string okText = "知道了", bool isWarning = false)
        {
            var dlg = BuildWindow(owner, title, message, isWarning ? "!" : "i",
                isWarning ? Color.FromRgb(245, 158, 11) : Color.FromRgb(20, 184, 166),
                okText, null,
                isWarning ? Color.FromRgb(217, 119, 6) : Color.FromRgb(16, 185, 129),
                isWarning ? Colors.White : Color.FromRgb(4, 21, 14),
                out Button btnOk, out _);

            btnOk.Click += (s, e) => dlg.Close();
            dlg.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape || e.Key == Key.Enter) { dlg.Close(); e.Handled = true; }
            };

            dlg.ShowDialog();
        }

        private static Window BuildWindow(
            Window owner, string title, string message, string iconGlyph, Color iconColor,
            string primaryText, string secondaryText, Color primaryBg, Color primaryFg,
            out Button outPrimary, out Button outSecondary)
        {
            var win = new Window
            {
                Title = title,
                Width = 440,
                SizeToContent = SizeToContent.Height,
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Topmost = (owner == null),
                WindowStartupLocation = (owner != null && owner.IsVisible)
                    ? WindowStartupLocation.CenterOwner
                    : WindowStartupLocation.CenterScreen
            };
            if (owner != null && owner.IsVisible) win.Owner = owner;

            var card = new Border
            {
                Margin = new Thickness(14),
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(15, 21, 31)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(45, 58, 79)),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect
                {
                    BlurRadius = 20,
                    ShadowDepth = 6,
                    Direction = 270,
                    Color = Colors.Black,
                    Opacity = 0.65
                }
            };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Header bar (draggable)
            var header = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(11, 15, 22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(11, 11, 0, 0),
                Padding = new Thickness(14, 0, 8, 0)
            };
            header.MouseLeftButtonDown += (s, e) => { try { win.DragMove(); } catch { } };

            var headerGrid = new Grid();
            var txtTitle = new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                VerticalAlignment = VerticalAlignment.Center
            };
            var btnCloseX = new Button
            {
                Content = "✕",
                Width = 28,
                Height = 26,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184)),
                Cursor = Cursors.Hand,
                FontSize = 12
            };
            btnCloseX.Click += (s, e) => win.Close();
            headerGrid.Children.Add(txtTitle);
            headerGrid.Children.Add(btnCloseX);
            header.Child = headerGrid;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            // Body
            var body = new Grid { Margin = new Thickness(18, 18, 18, 16) };
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var badge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                UseLayoutRounding = false,
                Background = new SolidColorBrush(Color.FromArgb(40, iconColor.R, iconColor.G, iconColor.B)),
                BorderBrush = new SolidColorBrush(iconColor),
                BorderThickness = new Thickness(1.5),
                Margin = new Thickness(0, 2, 14, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            badge.Child = new TextBlock
            {
                Text = iconGlyph,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(iconColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(badge, 0);
            body.Children.Add(badge);

            var txtMsg = new TextBlock
            {
                Text = message,
                FontSize = 12.5,
                LineHeight = 20,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txtMsg, 1);
            body.Children.Add(txtMsg);
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            // Footer buttons
            var footer = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(11, 15, 22)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                BorderThickness = new Thickness(0, 1, 0, 0),
                CornerRadius = new CornerRadius(0, 0, 11, 11),
                Padding = new Thickness(16, 11, 16, 11)
            };
            var btnRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            outPrimary = CreateFlatButton(primaryText, primaryBg, primaryBg, primaryFg, true);
            outSecondary = null;
            if (!string.IsNullOrEmpty(secondaryText))
            {
                outSecondary = CreateFlatButton(secondaryText,
                    Color.FromRgb(26, 34, 48), Color.FromRgb(51, 65, 85), Color.FromRgb(226, 232, 240), false);
                outSecondary.Margin = new Thickness(0, 0, 8, 0);
                btnRow.Children.Add(outSecondary);
            }
            btnRow.Children.Add(outPrimary);
            footer.Child = btnRow;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            card.Child = root;
            win.Content = card;
            return win;
        }

        private static Button CreateFlatButton(string text, Color bg, Color border, Color fg, bool isPrimary)
        {
            var btn = new Button
            {
                Content = text,
                MinWidth = 84,
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                FontSize = 12,
                FontWeight = isPrimary ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = new SolidColorBrush(fg),
                Background = new SolidColorBrush(bg),
                BorderBrush = new SolidColorBrush(border),
                BorderThickness = new Thickness(1),
                FocusVisualStyle = null,
                Cursor = Cursors.Hand
            };
            var template = new ControlTemplate(typeof(Button));
            var bdFactory = new FrameworkElementFactory(typeof(Border));
            bdFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
            bdFactory.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bdFactory.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bdFactory.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            bdFactory.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bdFactory.AppendChild(cpFactory);
            template.VisualTree = bdFactory;
            btn.Template = template;
            return btn;
        }
    }
}
