using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using CatPawLock.Core;
using CatPawLock.Native;

namespace CatPawLock.UI
{
    internal sealed class LockOverlayWindow : Window
    {
        private readonly Border _capsuleCard;
        private readonly TextBlock _titleText;
        private readonly Border _scopeTag;
        private readonly TextBlock _scopeTagText;
        private readonly TextBlock _hintText;
        private readonly StackPanel _dotsPanel;
        private readonly List<Ellipse> _dots = new List<Ellipse>();
        private readonly Border _unlockButton;
        private readonly TextBlock _unlockButtonText;

        private bool _clickThrough;

        public event Action UnlockRequested;

        public LockOverlayWindow()
        {
            Title = "CatPawLock 状态提示";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            Border outerHost = new Border();
            outerHost.Padding = new Thickness(12);
            outerHost.Background = Brushes.Transparent;

            _capsuleCard = new Border();
            _capsuleCard.Background = Theme.OverlayBg;
            _capsuleCard.BorderBrush = Theme.LockedOrangeBorder;
            _capsuleCard.BorderThickness = new Thickness(1.2);
            _capsuleCard.CornerRadius = new CornerRadius(22);
            _capsuleCard.Padding = new Thickness(13, 10, 14, 10);
            _capsuleCard.Effect = new DropShadowEffect
            {
                Color = Theme.ShadowColor,
                BlurRadius = 18,
                ShadowDepth = 5,
                Opacity = 0.16
            };

            Grid layout = new Grid();
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            layout.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left paw badge
            Border pawBadge = new Border();
            pawBadge.Width = 36;
            pawBadge.Height = 36;
            pawBadge.CornerRadius = new CornerRadius(18);
            pawBadge.Background = Theme.LockedOrangeSoft;
            pawBadge.BorderBrush = Theme.LockedOrangeBorder;
            pawBadge.BorderThickness = new Thickness(1);
            pawBadge.VerticalAlignment = VerticalAlignment.Center;
            pawBadge.Child = Theme.CreateCatPawVector(20, Theme.LockedOrange);
            Grid.SetColumn(pawBadge, 0);
            layout.Children.Add(pawBadge);

            // Middle content stack
            StackPanel mid = new StackPanel();
            mid.Margin = new Thickness(11, 0, 0, 0);
            mid.VerticalAlignment = VerticalAlignment.Center;

            StackPanel topRow = new StackPanel();
            topRow.Orientation = Orientation.Horizontal;
            topRow.VerticalAlignment = VerticalAlignment.Center;

            _titleText = new TextBlock();
            _titleText.Text = "键盘已锁住";
            _titleText.FontFamily = Theme.MainFont;
            _titleText.FontSize = 13;
            _titleText.FontWeight = FontWeights.SemiBold;
            _titleText.Foreground = Theme.TextPrimary;
            _titleText.VerticalAlignment = VerticalAlignment.Center;
            topRow.Children.Add(_titleText);

            _scopeTag = new Border();
            _scopeTag.Background = Theme.LockedOrangeSoft;
            _scopeTag.CornerRadius = new CornerRadius(7);
            _scopeTag.Padding = new Thickness(6, 1.5, 6, 1.5);
            _scopeTag.Margin = new Thickness(7, 0, 0, 0);
            _scopeTag.VerticalAlignment = VerticalAlignment.Center;

            _scopeTagText = new TextBlock();
            _scopeTagText.FontFamily = Theme.MainFont;
            _scopeTagText.FontSize = 10.5;
            _scopeTagText.Foreground = Theme.LockedOrange;
            _scopeTagText.Text = "含触控板";
            _scopeTag.Child = _scopeTagText;
            topRow.Children.Add(_scopeTag);

            mid.Children.Add(topRow);

            _hintText = new TextBlock();
            _hintText.FontFamily = Theme.MainFont;
            _hintText.FontSize = 11.5;
            _hintText.Foreground = Theme.TextSecondary;
            _hintText.Margin = new Thickness(0, 2.5, 0, 0);
            _hintText.Text = "输入 cat 或按 Ctrl+Alt+U 解锁";
            mid.Children.Add(_hintText);

            // Passphrase live dot progress row
            StackPanel progressRow = new StackPanel();
            progressRow.Orientation = Orientation.Horizontal;
            progressRow.VerticalAlignment = VerticalAlignment.Center;
            progressRow.Margin = new Thickness(0, 5.5, 0, 0);

            TextBlock progressLabel = new TextBlock();
            progressLabel.Text = "口令进度";
            progressLabel.FontFamily = Theme.MainFont;
            progressLabel.FontSize = 10.5;
            progressLabel.Foreground = Theme.TextMuted;
            progressLabel.VerticalAlignment = VerticalAlignment.Center;
            progressLabel.Margin = new Thickness(0, 0, 7, 0);
            progressRow.Children.Add(progressLabel);

            _dotsPanel = new StackPanel();
            _dotsPanel.Orientation = Orientation.Horizontal;
            _dotsPanel.VerticalAlignment = VerticalAlignment.Center;
            progressRow.Children.Add(_dotsPanel);

            mid.Children.Add(progressRow);
            Grid.SetColumn(mid, 1);
            layout.Children.Add(mid);

            // Right clickable unlock pill (shown when mouse is free)
            _unlockButton = new Border();
            _unlockButton.Margin = new Thickness(14, 0, 0, 0);
            _unlockButton.Height = 30;
            _unlockButton.Padding = new Thickness(12, 0, 12, 0);
            _unlockButton.CornerRadius = new CornerRadius(15);
            _unlockButton.Background = Theme.AccentSoft;
            _unlockButton.BorderBrush = Theme.AccentBorder;
            _unlockButton.BorderThickness = new Thickness(1);
            _unlockButton.VerticalAlignment = VerticalAlignment.Center;
            _unlockButton.Cursor = Cursors.Hand;

            _unlockButtonText = new TextBlock();
            _unlockButtonText.Text = "解锁";
            _unlockButtonText.FontFamily = Theme.MainFont;
            _unlockButtonText.FontSize = 12;
            _unlockButtonText.FontWeight = FontWeights.SemiBold;
            _unlockButtonText.Foreground = Theme.LockedOrange;
            _unlockButtonText.HorizontalAlignment = HorizontalAlignment.Center;
            _unlockButtonText.VerticalAlignment = VerticalAlignment.Center;
            _unlockButton.Child = _unlockButtonText;

            _unlockButton.MouseEnter += delegate { _unlockButton.Background = Theme.LockedOrangeSoft; };
            _unlockButton.MouseLeave += delegate { _unlockButton.Background = Theme.AccentSoft; };
            _unlockButton.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Action handler = UnlockRequested;
                if (handler != null) handler();
            };

            Grid.SetColumn(_unlockButton, 2);
            layout.Children.Add(_unlockButton);

            _capsuleCard.Child = layout;
            outerHost.Child = _capsuleCard;
            Content = outerHost;

            SourceInitialized += OnSourceInitialized;
            SizeChanged += delegate { PositionBottomRight(); };
        }

        public Border CapsuleCard { get { return _capsuleCard; } }
        public Border UnlockButtonElement { get { return _unlockButton; } }
        public TextBlock UnlockButtonLabel { get { return _unlockButtonText; } }
        public StackPanel DotsPanel { get { return _dotsPanel; } }

        public void UpdateDisplay(AppSettings settings, int matchedLength, int targetLength, bool mouseFullyBlocked)
        {
            HotkeySpec unlockSpec = settings.GetUnlockHotkeySpec();
            _hintText.Text = string.Format("输入 {0} 或按 {1} 解锁", settings.UnlockPassphrase, unlockSpec.ToCompactString());

            if (settings.LockTouchpad && settings.LockMouse)
            {
                _scopeTagText.Text = "键盘 + 触控板 + 鼠标";
            }
            else if (settings.LockTouchpad)
            {
                _scopeTagText.Text = "键盘 + 触控板";
            }
            else if (settings.LockMouse)
            {
                _scopeTagText.Text = "键盘 + 鼠标";
            }
            else
            {
                _scopeTagText.Text = "仅键盘";
            }

            _unlockButton.Visibility = mouseFullyBlocked ? Visibility.Collapsed : Visibility.Visible;
            _clickThrough = mouseFullyBlocked;
            ApplyExtendedWindowStyles();

            UpdateProgressDots(matchedLength, targetLength);
            PositionBottomRight();
        }

        public void UpdateProgressDots(int matchedLength, int targetLength)
        {
            int count = targetLength > 0 ? targetLength : 3;
            if (_dots.Count != count)
            {
                _dots.Clear();
                _dotsPanel.Children.Clear();
                for (int i = 0; i < count; i++)
                {
                    Ellipse dot = new Ellipse();
                    dot.Width = 8;
                    dot.Height = 8;
                    dot.Margin = new Thickness(i == 0 ? 0 : 6, 0, 0, 0);
                    dot.VerticalAlignment = VerticalAlignment.Center;
                    _dots.Add(dot);
                    _dotsPanel.Children.Add(dot);
                }
            }

            for (int i = 0; i < _dots.Count; i++)
            {
                bool lit = i < matchedLength;
                _dots[i].Fill = lit ? Theme.Accent : Theme.DotUnlit;
                _dots[i].Width = lit ? 9 : 8;
                _dots[i].Height = lit ? 9 : 8;
            }
        }

        public void PositionBottomRight()
        {
            Rect workArea = SystemParameters.WorkArea;
            double width = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
            double height = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;
            if (width <= 0) width = 340;
            if (height <= 0) height = 96;

            Left = Math.Max(workArea.Left + 8, workArea.Right - width - 14);
            Top = Math.Max(workArea.Top + 8, workArea.Bottom - height - 14);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            ApplyExtendedWindowStyles();
            PositionBottomRight();
        }

        private void ApplyExtendedWindowStyles()
        {
            WindowInteropHelper helper = new WindowInteropHelper(this);
            if (helper.Handle == IntPtr.Zero)
            {
                return;
            }

            int exStyle = NativeMethods.GetWindowLong(helper.Handle, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
            if (_clickThrough)
            {
                exStyle |= NativeMethods.WS_EX_TRANSPARENT;
            }
            else
            {
                exStyle &= ~NativeMethods.WS_EX_TRANSPARENT;
            }
            NativeMethods.SetWindowLong(helper.Handle, NativeMethods.GWL_EXSTYLE, exStyle);
        }
    }
}
