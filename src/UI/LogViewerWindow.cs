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
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;

            TextBlock title = new TextBlock();
            title.Text = "CatPawLock · 最近日志";
            title.FontFamily = Theme.MainFont;
            title.FontSize = 13.5;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.TextPrimary;
            title.VerticalAlignment = VerticalAlignment.Center;
            brand.Children.Add(title);

            TextBlock privacy = new TextBlock();
            privacy.Text = "  只读 · 不记录按键/口令";
            privacy.FontFamily = Theme.MainFont;
            privacy.FontSize = 10.5;
            privacy.Foreground = Theme.TextMuted;
            privacy.VerticalAlignment = VerticalAlignment.Center;
            privacy.Margin = new Thickness(6, 0, 0, 0);
            brand.Children.Add(privacy);

            Grid.SetColumn(brand, 0);
            headerGrid.Children.Add(brand);

            Border closeBtn = CreateHeaderButton(Theme.CreateCloseIcon(12, Theme.TextSecondary), "关闭");
            closeBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Close();
            };
            Grid.SetColumn(closeBtn, 1);
            headerGrid.Children.Add(closeBtn);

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
            root.Children.Add(_scroller);

            // Footer buttons
            Border footer = new Border();
            footer.Padding = new Thickness(16, 8, 16, 12);
            footer.Background = Brushes.Transparent;
            DockPanel.SetDock(footer, Dock.Bottom);

            StackPanel buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;

            WarmButton openFolderBtn = new WarmButton(
                "打开日志文件夹",
                Theme.SubtleFill,
                Theme.AccentSoft,
                Theme.AccentBorder,
                Theme.TextPrimary);
            openFolderBtn.Height = 34;
            openFolderBtn.Margin = new Thickness(0, 0, 8, 0);
            openFolderBtn.Clicked += delegate { OpenLogFolder(); };
            buttons.Children.Add(openFolderBtn);

            WarmButton refreshBtn = new WarmButton(
                "刷新",
                Theme.Accent,
                Theme.AccentHover,
                Theme.AccentPressed,
                Theme.White);
            refreshBtn.Height = 34;
            refreshBtn.Clicked += delegate { Refresh(); };
            buttons.Children.Add(refreshBtn);

            footer.Child = buttons;
            root.Children.Add(footer);

            shell.Child = root;
            outer.Child = shell;
            Content = outer;

            Loaded += delegate { Refresh(); };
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
                lines = _logger.ReadRecentLines(300);
            }
            else
            {
                lines = _demoLines ?? new string[0];
            }

            if (lines == null || lines.Length == 0)
            {
                _logText.Text = "（暂无日志。程序启动或发生锁定/解锁后，这里会显示最近记录。）";
                _logText.Foreground = Theme.TextMuted;
            }
            else
            {
                _logText.Text = string.Join(Environment.NewLine, lines);
                _logText.Foreground = Theme.TextPrimary;
            }
            _scroller.ScrollToEnd();
        }

        private void OpenLogFolder()
        {
            string dir = _logger != null ? _logger.DirectoryPath : LogService.DefaultDirectory;
            try
            {
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch
            {
            }
        }

        private static Border CreateHeaderButton(UIElement icon, string tooltip)
        {
            Border btn = new Border();
            btn.Width = 28;
            btn.Height = 28;
            btn.CornerRadius = new CornerRadius(8);
            btn.Background = Brushes.Transparent;
            btn.Cursor = Cursors.Hand;
            btn.ToolTip = tooltip;
            btn.Child = icon;
            btn.MouseEnter += delegate { btn.Background = Theme.SubtleFill; };
            btn.MouseLeave += delegate { btn.Background = Brushes.Transparent; };
            return btn;
        }
    }
}
