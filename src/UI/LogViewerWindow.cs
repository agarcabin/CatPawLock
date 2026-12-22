using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using CatPawLock.Core;

namespace CatPawLock.UI
{
    /// <summary>
    /// Read-only recent-log viewer. Shows the newest log lines; offers "open log folder"
    /// and "refresh". No log editing, no clearing — logs stay local and append-only.
    /// </summary>
    internal sealed class LogViewerWindow : Window
    {
        private readonly LogService _logger;
        private string[] _demoLines;
        private readonly TextBlock _logText;
        private readonly ScrollViewer _scroller;
        public event Action ReturnedHome;

        public LogViewerWindow() : this(null)
        {
        }

        public LogViewerWindow(LogService logger)
        {
            _logger = logger;

            Title = AppInfo.Title;
            Width = 560;
            Height = 460;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.CanResize;
            MinWidth = 420;
            MinHeight = 320;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            Border outer = new Border();
            outer.Padding = new Thickness(14);
            outer.Background = Brushes.Transparent;

            Border shell = new Border();
            shell.CornerRadius = new CornerRadius(18);
            shell.Background = Theme.WindowBg;
            shell.BorderBrush = Theme.BorderBrush;
            shell.BorderThickness = new Thickness(1);
            shell.Effect = new DropShadowEffect
            {
                Color = Theme.ShadowColor,
                BlurRadius = 22,
                ShadowDepth = 6,
                Opacity = 0.14
            };

            DockPanel root = new DockPanel();
            root.LastChildFill = true;

            // Header (draggable)
            Border header = new Border();
            header.Height = 40;
            header.Padding = new Thickness(16, 8, 10, 4);
            header.Background = Brushes.Transparent;
            DockPanel.SetDock(header, Dock.Top);

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;

            TextBlock title = new TextBlock();
            title.Text = "CatPawLock · 最近记录";
            title.FontFamily = Theme.MainFont;
            title.FontSize = 13.5;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.TextPrimary;
            title.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(title);

            TextBlock privacy = new TextBlock();
            privacy.Text = "  只在这台电脑保存";
            privacy.FontFamily = Theme.MainFont;
            privacy.FontSize = 10.5;
            privacy.Foreground = Theme.TextMuted;
            privacy.VerticalAlignment = VerticalAlignment.Center;
            privacy.Margin = new Thickness(6, 0, 0, 0);
            brand.Children.Add(privacy);

            Grid.SetColumn(brand, 0);
            headerGrid.Children.Add(brand);

            header.Child = headerGrid;
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };
            root.Children.Add(header);

            // Log content
            _scroller = new ScrollViewer();
            _scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            _scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            _scroller.Padding = new Thickness(16, 6, 16, 6);

            _logText = new TextBlock();
            _logText.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI, Segoe UI");
            _logText.FontSize = 11.5;
            _logText.Foreground = Theme.TextPrimary;
            _logText.TextWrapping = TextWrapping.Wrap;
            _logText.LineHeight = 17;
            _scroller.Content = _logText;


            // Footer buttons
            Border footer = new Border();
            footer.Padding = new Thickness(16, 8, 16, 12);
            footer.Background = Brushes.Transparent;
            DockPanel.SetDock(footer, Dock.Bottom);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;

            WarmButton refreshBtn = new WarmButton(
                "刷新",
                Theme.Accent,
                Theme.AccentHover,
                Theme.AccentPressed,
                Theme.White);
            refreshBtn.Height = 34;
            refreshBtn.Clicked += delegate { Refresh(); };
            buttons.Children.Add(refreshBtn);

            WarmButton homeBtn = new WarmButton(
                "返回首页",
                Theme.SubtleFill,
                Theme.AccentSoft,
                Theme.AccentBorder,
                Theme.TextPrimary);
            homeBtn.Height = 34;
            homeBtn.Margin = new Thickness(0, 0, 8, 0);
            homeBtn.Clicked += delegate { Close(); };
            buttons.Children.Insert(0, homeBtn);

            footer.Child = buttons;
            root.Children.Add(footer);
            root.Children.Add(_scroller);

            shell.Child = root;
            outer.Child = shell;
            Content = outer;

            Loaded += delegate { Refresh(); };
            Closed += delegate { if (ReturnedHome != null) ReturnedHome(); };
        }

        public void SetDemoLines(string[] lines)
        {
            _demoLines = lines;
        }

        private void Refresh()
        {
            string[] lines;
            if (_logger != null)
            {
                var messages = new System.Collections.Generic.List<string>();
                foreach (string line in _logger.ReadRecentLines(300))
                {
                    if (line.Length < 28) continue;
                    string category = line.Substring(24);
                    string message = category.StartsWith("[锁定]") ? "已保护键盘！"
                        : category.StartsWith("[解锁]") ? "已解除保护"
                        : category.StartsWith("[启动]") ? "开始守护" : null;
                    if (message != null) messages.Add(line.Substring(0, 16).Replace('T', ' ') + "　" + message);
                }
                messages.Reverse();
                lines = messages.ToArray();
            }
            else
            {
                lines = _demoLines ?? new string[0];
            }

            if (lines == null || lines.Length == 0)
            {
                _logText.Text = "（暂无记录。锁定或解锁后，这里会显示最近记录。）";
                _logText.Foreground = Theme.TextMuted;
            }
            else
            {
                _logText.Text = string.Join(Environment.NewLine, lines);
                _logText.Foreground = Theme.TextPrimary;
            }
            _scroller.ScrollToTop();
        }

    }
}
