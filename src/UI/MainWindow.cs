using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using CatPawLock.Core;
using CatPawLock.Native;

namespace CatPawLock.UI
{
    internal sealed class MainWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly bool _demoMode;

        private readonly Border _windowShell;
        private readonly StackPanel _contentStack;

        // Hero card elements
        private readonly Border _heroCard;
        private readonly Border _heroBadge;
        private readonly TextBlock _heroTitle;
        private readonly Border _countPill;
        private readonly Ellipse _countDot;
        private readonly TextBlock _countText;
        private readonly Border _pauseLinkPill;
        private readonly TextBlock _pauseLinkText;
        private readonly WarmButton _primaryActionButton;

        // Auto detect card elements
        private readonly Border _autoDetectCard;
        private readonly WarmToggleSwitch _autoDetectToggle;
        private readonly SegmentedPillSelector _sensitivityPill;
        private readonly TextBlock _sensitivityRuleText;
        private readonly WarmToggleSwitch _holdKeyToggle;
        private readonly WarmStepper _holdKeyStepper;
        private readonly TextBlock _holdKeySubtitle;

        // Lock scope card elements
        private readonly Border _scopeCard;
        private readonly WarmToggleSwitch _lockTouchpadToggle;
        private readonly WarmToggleSwitch _lockMouseToggle;
        private readonly Ellipse _pointerStatusDot;
        private readonly TextBlock _pointerStatusText;

        // Settings card elements
        private readonly Border _settingsCard;
        private readonly Border _passphraseBoxBorder;
        private readonly TextBox _passphraseInput;
        private readonly TextBlock _passphraseHint;
        private readonly Border _timeoutButton;
        private readonly TextBlock _timeoutValueText;
        private readonly Popup _timeoutPopup;
        private readonly HotkeyRecorderControl _lockHotkeyRecorder;
        private readonly HotkeyRecorderControl _unlockHotkeyRecorder;
        private readonly WarmToggleSwitch _showOverlayToggle;
        private readonly WarmToggleSwitch _startupToggle;

        // Privacy & evidence elements (merged into the settings card)
        private readonly WarmToggleSwitch _photoToggle;

        // Footer
        private readonly TextBlock _footerText;

        private bool _isUpdatingUi;
        private bool _allowRealClose;
        private uint _wakeWindowMessage;

        public event Action LockOrUnlockRequested;
        public event Action TogglePauseRequested;
        public event Action SettingsModified;
        public event Action<bool> HotkeyRecordingChanged;
        public event Action<bool> StartupToggleChanged;
        public event Action ClearPhotosRequested;

        public MainWindow(AppSettings settings, bool demoMode, uint wakeWindowMessage)
        {
            _settings = settings;
            _demoMode = demoMode;
            _wakeWindowMessage = wakeWindowMessage;

            Title = AppInfo.Title;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Width = 476;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            double maxH = SystemParameters.WorkArea.Height - 20;
            if (maxH > 500)
            {
                MaxHeight = maxH;
            }

            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);

            // Outer padding hosts warm soft window shadow
            Border outerFrame = new Border();
            outerFrame.Padding = new Thickness(14);
            outerFrame.Background = Brushes.Transparent;

            _windowShell = new Border();
            _windowShell.Width = 448;
            _windowShell.CornerRadius = new CornerRadius(22);
            _windowShell.Background = Theme.WindowBg;
            _windowShell.BorderBrush = Theme.BorderBrush;
            _windowShell.BorderThickness = new Thickness(1);
            _windowShell.Effect = new DropShadowEffect
            {
                Color = Theme.ShadowColor,
                BlurRadius = 22,
                ShadowDepth = 6,
                Opacity = 0.14
            };

            DockPanel rootDock = new DockPanel();
            rootDock.LastChildFill = true;

            // Header bar (draggable)
            Border headerBar = BuildHeaderBar();
            DockPanel.SetDock(headerBar, Dock.Top);
            rootDock.Children.Add(headerBar);

            // Scrollable body (zero scrollbar on normal screens; graceful fallback on ultra-small screens)
            ScrollViewer scroller = new ScrollViewer();
            scroller.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            scroller.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            scroller.Padding = new Thickness(15, 0, 15, 3);
            scroller.BorderThickness = new Thickness(0);

            _contentStack = new StackPanel();

            // 1. Hero Card
            _heroCard = CreateCard(new Thickness(16, 10, 16, 10), new Thickness(0, 0, 0, 6));
            StackPanel heroStack = new StackPanel();
            heroStack.HorizontalAlignment = HorizontalAlignment.Stretch;

            _heroBadge = new Border();
            _heroBadge.Width = 36;
            _heroBadge.Height = 36;
            _heroBadge.CornerRadius = new CornerRadius(18);
            _heroBadge.BorderThickness = new Thickness(1.2);
            _heroBadge.HorizontalAlignment = HorizontalAlignment.Center;
            _heroBadge.Child = Theme.CreateCatPawVector(20, Theme.ActiveGreen);
            heroStack.Children.Add(_heroBadge);

            _heroTitle = new TextBlock();
            _heroTitle.FontFamily = Theme.MainFont;
            _heroTitle.FontSize = 16;
            _heroTitle.FontWeight = FontWeights.Bold;
            _heroTitle.Foreground = Theme.TextPrimary;
            _heroTitle.HorizontalAlignment = HorizontalAlignment.Center;
            _heroTitle.TextAlignment = TextAlignment.Center;
            _heroTitle.Margin = new Thickness(0, 3, 0, 0);
            _heroTitle.Text = "肉垫监测中";
            heroStack.Children.Add(_heroTitle);

            // Status count pill + quick pause toggle
            StackPanel subPillRow = new StackPanel();
            subPillRow.Orientation = Orientation.Horizontal;
            subPillRow.HorizontalAlignment = HorizontalAlignment.Center;
            subPillRow.Margin = new Thickness(0, 3, 0, 0);

            _countPill = new Border();
            _countPill.CornerRadius = new CornerRadius(11);
            _countPill.Padding = new Thickness(10, 2.5, 10, 2.5);
            _countPill.BorderThickness = new Thickness(1);
            _countPill.Background = Theme.ActiveGreenSoft;
            _countPill.BorderBrush = Theme.ActiveGreenBorder;

            StackPanel countInner = new StackPanel();
            countInner.Orientation = Orientation.Horizontal;
            countInner.VerticalAlignment = VerticalAlignment.Center;

            _countDot = new Ellipse();
            _countDot.Width = 6.5;
            _countDot.Height = 6.5;
            _countDot.Fill = Theme.ActiveGreen;
            _countDot.VerticalAlignment = VerticalAlignment.Center;
            _countDot.Margin = new Thickness(0, 0, 6, 0);
            countInner.Children.Add(_countDot);

            _countText = new TextBlock();
            _countText.FontFamily = Theme.MainFont;
            _countText.FontSize = 11.5;
            _countText.Foreground = Theme.ActiveGreen;
            _countText.VerticalAlignment = VerticalAlignment.Center;
            _countText.Text = "今日已拦住 0 次踩键";
            countInner.Children.Add(_countText);

            _countPill.Child = countInner;
            subPillRow.Children.Add(_countPill);

            _pauseLinkPill = new Border();
            _pauseLinkPill.CornerRadius = new CornerRadius(11);
            _pauseLinkPill.Padding = new Thickness(9, 2.5, 9, 2.5);
            _pauseLinkPill.Margin = new Thickness(7, 0, 0, 0);
            _pauseLinkPill.Background = Theme.SubtleFill;
            _pauseLinkPill.BorderBrush = Theme.BorderBrush;
            _pauseLinkPill.BorderThickness = new Thickness(1);
            _pauseLinkPill.Cursor = Cursors.Hand;

            _pauseLinkText = new TextBlock();
            _pauseLinkText.FontFamily = Theme.MainFont;
            _pauseLinkText.FontSize = 11.5;
            _pauseLinkText.Foreground = Theme.TextSecondary;
            _pauseLinkText.Text = "临时暂停";
            _pauseLinkPill.Child = _pauseLinkText;

            _pauseLinkPill.MouseEnter += delegate { _pauseLinkPill.Background = Theme.PausedTaupeSoft; };
            _pauseLinkPill.MouseLeave += delegate { _pauseLinkPill.Background = Theme.SubtleFill; };
            _pauseLinkPill.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Action handler = TogglePauseRequested;
                if (handler != null) handler();
            };
            subPillRow.Children.Add(_pauseLinkPill);

            heroStack.Children.Add(subPillRow);

            _primaryActionButton = new WarmButton(
                "立即锁住键盘",
                Theme.Accent,
                Theme.AccentHover,
                Theme.AccentPressed,
                Theme.White);
            _primaryActionButton.Margin = new Thickness(0, 5, 0, 0);
            _primaryActionButton.Height = 34;
            _primaryActionButton.Clicked += delegate
            {
                Action handler = LockOrUnlockRequested;
                if (handler != null) handler();
            };
            heroStack.Children.Add(_primaryActionButton);

            _heroCard.Child = heroStack;
            _contentStack.Children.Add(_heroCard);

            // 2. Auto Cat Paw Detection Card
            _autoDetectCard = CreateCard(new Thickness(14, 8, 14, 8), new Thickness(0, 0, 0, 6));
            StackPanel detectStack = new StackPanel();

            Grid detectHeader = new Grid();
            detectHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            detectHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel detectTitleGroup = new StackPanel();
            detectTitleGroup.VerticalAlignment = VerticalAlignment.Center;
            TextBlock detectTitle = CreateSectionTitle("自动猫爪检测");
            detectTitleGroup.Children.Add(detectTitle);
            Grid.SetColumn(detectTitleGroup, 0);
            detectHeader.Children.Add(detectTitleGroup);

            _autoDetectToggle = new WarmToggleSwitch(_settings.AutoDetectEnabled, Theme.ActiveGreen);
            _autoDetectToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.AutoDetectEnabled = val;
                UpdateSensitivityEnabledOpacity();
                RaiseSettingsModified();
            };
            Grid.SetColumn(_autoDetectToggle, 1);
            detectHeader.Children.Add(_autoDetectToggle);
            detectStack.Children.Add(detectHeader);

            _sensitivityPill = new SegmentedPillSelector(
                new string[] { "轻柔", "标准", "灵敏" },
                (int)_settings.Sensitivity);
            _sensitivityPill.Margin = new Thickness(0, 4, 0, 0);
            _sensitivityPill.SelectionChanged += delegate(int idx)
            {
                if (_isUpdatingUi) return;
                _settings.Sensitivity = (SensitivityLevel)idx;
                _sensitivityRuleText.Text = SensitivityProfile.FromLevel(_settings.Sensitivity).ShortRuleText;
                RaiseSettingsModified();
            };
            detectStack.Children.Add(_sensitivityPill);

            _sensitivityRuleText = new TextBlock();
            _sensitivityRuleText.FontFamily = Theme.MainFont;
            _sensitivityRuleText.FontSize = 11;
            _sensitivityRuleText.Foreground = Theme.TextSecondary;
            _sensitivityRuleText.TextWrapping = TextWrapping.Wrap;
            _sensitivityRuleText.LineHeight = 15.5;
            _sensitivityRuleText.Margin = new Thickness(2, 2, 2, 0);
            _sensitivityRuleText.Text = SensitivityProfile.FromLevel(_settings.Sensitivity).ShortRuleText;
            detectStack.Children.Add(_sensitivityRuleText);

            // Hold-key timeout channel (shares the auto-detect trigger path & counter)
            Border holdDivider = CreateHairlineDivider();
            holdDivider.Margin = new Thickness(0, 5, 0, 0);
            detectStack.Children.Add(holdDivider);

            Grid holdRow = new Grid();
            holdRow.Margin = new Thickness(0, 4, 0, 0);
            holdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            holdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel holdLeft = new StackPanel();
            holdLeft.VerticalAlignment = VerticalAlignment.Center;

            TextBlock holdTitle = new TextBlock();
            holdTitle.Text = "按住超时检测";
            holdTitle.FontFamily = Theme.MainFont;
            holdTitle.FontSize = 12.8;
            holdTitle.FontWeight = FontWeights.Medium;
            holdTitle.Foreground = Theme.TextPrimary;
            holdLeft.Children.Add(holdTitle);

            _holdKeySubtitle = new TextBlock();
            _holdKeySubtitle.FontFamily = Theme.MainFont;
            _holdKeySubtitle.FontSize = 10.5;
            _holdKeySubtitle.Foreground = Theme.TextSecondary;
            _holdKeySubtitle.Text = "任意键持续按住超过设定秒数即锁（1–10 秒）";
            _holdKeySubtitle.Margin = new Thickness(0, 1, 0, 0);
            holdLeft.Children.Add(_holdKeySubtitle);

            Grid.SetColumn(holdLeft, 0);
            holdRow.Children.Add(holdLeft);

            StackPanel holdRight = new StackPanel();
            holdRight.Orientation = Orientation.Horizontal;
            holdRight.VerticalAlignment = VerticalAlignment.Center;
            holdRight.Margin = new Thickness(8, 0, 0, 0);

            _holdKeyStepper = new WarmStepper(
                AppSettings.HoldKeySecondsMin,
                AppSettings.HoldKeySecondsMax,
                _settings.HoldKeySeconds);
            _holdKeyStepper.ValueChanged += delegate(int val)
            {
                if (_isUpdatingUi) return;
                _settings.HoldKeySeconds = val;
                RaiseSettingsModified();
            };
            holdRight.Children.Add(_holdKeyStepper);

            TextBlock secLabel = new TextBlock();
            secLabel.Text = "秒";
            secLabel.FontFamily = Theme.MainFont;
            secLabel.FontSize = 11;
            secLabel.Foreground = Theme.TextSecondary;
            secLabel.VerticalAlignment = VerticalAlignment.Center;
            secLabel.Margin = new Thickness(5, 0, 0, 0);
            holdRight.Children.Add(secLabel);

            _holdKeyToggle = new WarmToggleSwitch(_settings.HoldKeyEnabled, Theme.Accent);
            _holdKeyToggle.Margin = new Thickness(10, 0, 0, 0);
            _holdKeyToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.HoldKeyEnabled = val;
                UpdateHoldKeyEnabledOpacity();
                RaiseSettingsModified();
            };
            holdRight.Children.Add(_holdKeyToggle);

            Grid.SetColumn(holdRight, 1);
            holdRow.Children.Add(holdRight);
            detectStack.Children.Add(holdRow);

            _autoDetectCard.Child = detectStack;
            _contentStack.Children.Add(_autoDetectCard);

            // 3. Lock Scope Card
            _scopeCard = CreateCard(new Thickness(14, 8, 14, 8), new Thickness(0, 0, 0, 6));
            StackPanel scopeStack = new StackPanel();

            Grid scopeHeader = new Grid();
            scopeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scopeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock scopeTitle = CreateSectionTitle("锁定范围");
            scopeTitle.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(scopeTitle, 0);
            scopeHeader.Children.Add(scopeTitle);

            Border kbTag = new Border();
            kbTag.Background = Theme.ActiveGreenSoft;
            kbTag.BorderBrush = Theme.ActiveGreenBorder;
            kbTag.BorderThickness = new Thickness(1);
            kbTag.CornerRadius = new CornerRadius(9);
            kbTag.Padding = new Thickness(8, 2, 8, 2);
            TextBlock kbTagText = new TextBlock();
            kbTagText.Text = "键盘始终锁定";
            kbTagText.FontFamily = Theme.MainFont;
            kbTagText.FontSize = 10.5;
            kbTagText.Foreground = Theme.ActiveGreen;
            kbTag.Child = kbTagText;
            Grid.SetColumn(kbTag, 1);
            scopeHeader.Children.Add(kbTag);
            scopeStack.Children.Add(scopeHeader);

            _lockTouchpadToggle = new WarmToggleSwitch(_settings.LockTouchpad, Theme.Accent);
            _lockTouchpadToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.LockTouchpad = val;
                RaiseSettingsModified();
            };
            scopeStack.Children.Add(CreateToggleRow(
                Theme.CreateTouchpadIcon(16, Theme.TextSecondary),
                "锁定笔记本触控板",
                "防猫咪趴在掌托上乱点窗口",
                _lockTouchpadToggle,
                new Thickness(0, 5, 0, 4)));

            scopeStack.Children.Add(CreateHairlineDivider());

            _lockMouseToggle = new WarmToggleSwitch(_settings.LockMouse, Theme.Accent);
            _lockMouseToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.LockMouse = val;
                RaiseSettingsModified();
            };
            scopeStack.Children.Add(CreateToggleRow(
                Theme.CreateMouseIcon(16, Theme.TextSecondary),
                "同时锁定鼠标",
                "关闭时仍可用鼠标点击托盘或胶囊解锁",
                _lockMouseToggle,
                new Thickness(0, 4, 0, 4)));

            // Live pointer device status bar
            Border deviceStrip = new Border();
            deviceStrip.Background = Theme.WindowBg;
            deviceStrip.CornerRadius = new CornerRadius(8.5);
            deviceStrip.Padding = new Thickness(9, 3, 9, 3);

            Grid stripGrid = new Grid();
            stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            stripGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _pointerStatusDot = new Ellipse();
            _pointerStatusDot.Width = 6;
            _pointerStatusDot.Height = 6;
            _pointerStatusDot.Fill = Theme.ActiveGreen;
            _pointerStatusDot.VerticalAlignment = VerticalAlignment.Center;
            _pointerStatusDot.Margin = new Thickness(0, 0, 6, 0);
            Grid.SetColumn(_pointerStatusDot, 0);
            stripGrid.Children.Add(_pointerStatusDot);

            _pointerStatusText = new TextBlock();
            _pointerStatusText.FontFamily = Theme.MainFont;
            _pointerStatusText.FontSize = 10.8;
            _pointerStatusText.Foreground = Theme.TextSecondary;
            _pointerStatusText.TextTrimming = TextTrimming.CharacterEllipsis;
            _pointerStatusText.VerticalAlignment = VerticalAlignment.Center;
            _pointerStatusText.Text = "正在检测指针设备...";
            Grid.SetColumn(_pointerStatusText, 1);
            stripGrid.Children.Add(_pointerStatusText);

            deviceStrip.Child = stripGrid;
            scopeStack.Children.Add(deviceStrip);

            _scopeCard.Child = scopeStack;
            _contentStack.Children.Add(_scopeCard);

            // 4. Unlock & General Settings Card
            _settingsCard = CreateCard(new Thickness(14, 8, 14, 8), new Thickness(0, 0, 0, 6));
            StackPanel settingsStack = new StackPanel();
            settingsStack.Children.Add(CreateSectionTitle("解锁与常规设置"));

            // Row 1: Passphrase + Auto-Unlock Timeout
            Grid row1 = new Grid();
            row1.Margin = new Thickness(0, 5, 0, 0);
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel passCol = new StackPanel();
            Grid passLabelRow = new Grid();
            passLabelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            passLabelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock passLabel = CreateFieldLabel("盲打解锁口令");
            Grid.SetColumn(passLabel, 0);
            passLabelRow.Children.Add(passLabel);

            _passphraseHint = new TextBlock();
            _passphraseHint.FontFamily = Theme.MainFont;
            _passphraseHint.FontSize = 10.2;
            _passphraseHint.Foreground = Theme.TextMuted;
            _passphraseHint.Text = "2–10位字母/数字";
            _passphraseHint.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(_passphraseHint, 1);
            passLabelRow.Children.Add(_passphraseHint);
            passCol.Children.Add(passLabelRow);

            _passphraseBoxBorder = new Border();
            _passphraseBoxBorder.Height = 26;
            _passphraseBoxBorder.Margin = new Thickness(0, 3.5, 0, 0);
            _passphraseBoxBorder.CornerRadius = new CornerRadius(8.5);
            _passphraseBoxBorder.Background = Theme.WindowBg;
            _passphraseBoxBorder.BorderBrush = Theme.BorderBrush;
            _passphraseBoxBorder.BorderThickness = new Thickness(1);
            _passphraseBoxBorder.Padding = new Thickness(8, 0, 8, 0);

            _passphraseInput = new TextBox();
            _passphraseInput.FontFamily = Theme.MainFont;
            _passphraseInput.FontSize = 12;
            _passphraseInput.Foreground = Theme.TextPrimary;
            _passphraseInput.Background = Brushes.Transparent;
            _passphraseInput.BorderThickness = new Thickness(0);
            _passphraseInput.VerticalContentAlignment = VerticalAlignment.Center;
            _passphraseInput.HorizontalContentAlignment = HorizontalAlignment.Center;
            _passphraseInput.MaxLength = UnlockPassphraseMatcher.MaxLength;
            _passphraseInput.Text = _settings.UnlockPassphrase;
            _passphraseInput.CaretBrush = Theme.Accent;
            _passphraseInput.GotFocus += delegate { _passphraseBoxBorder.BorderBrush = Theme.Accent; };
            _passphraseInput.LostFocus += OnPassphraseLostFocus;
            _passphraseInput.TextChanged += OnPassphraseTextChanged;
            _passphraseBoxBorder.Child = _passphraseInput;
            passCol.Children.Add(_passphraseBoxBorder);

            Grid.SetColumn(passCol, 0);
            row1.Children.Add(passCol);

            // Auto unlock dropdown (3-column balanced grid so label is mathematically centered)
            StackPanel timeoutCol = new StackPanel();
            timeoutCol.Children.Add(CreateFieldLabel("超时自动解锁"));

            _timeoutButton = new Border();
            _timeoutButton.Height = 26;
            _timeoutButton.Margin = new Thickness(0, 3.5, 0, 0);
            _timeoutButton.CornerRadius = new CornerRadius(8.5);
            _timeoutButton.Background = Theme.WindowBg;
            _timeoutButton.BorderBrush = Theme.BorderBrush;
            _timeoutButton.BorderThickness = new Thickness(1);
            _timeoutButton.Padding = new Thickness(8, 0, 8, 0);
            _timeoutButton.Cursor = Cursors.Hand;

            Grid timeoutInner = new Grid();
            timeoutInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            timeoutInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            timeoutInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });

            _timeoutValueText = new TextBlock();
            _timeoutValueText.FontFamily = Theme.MainFont;
            _timeoutValueText.FontSize = 12;
            _timeoutValueText.Foreground = Theme.TextPrimary;
            _timeoutValueText.VerticalAlignment = VerticalAlignment.Center;
            _timeoutValueText.HorizontalAlignment = HorizontalAlignment.Center;
            _timeoutValueText.Text = FormatTimeoutLabel(_settings.AutoUnlockMinutes);
            Grid.SetColumn(_timeoutValueText, 1);
            timeoutInner.Children.Add(_timeoutValueText);

            TextBlock chevron = new TextBlock();
            chevron.Text = "▾";
            chevron.FontSize = 10.5;
            chevron.Foreground = Theme.TextSecondary;
            chevron.HorizontalAlignment = HorizontalAlignment.Right;
            chevron.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(chevron, 2);
            timeoutInner.Children.Add(chevron);

            _timeoutButton.Child = timeoutInner;

            _timeoutPopup = BuildTimeoutPopup();
            _timeoutButton.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _timeoutPopup.IsOpen = !_timeoutPopup.IsOpen;
            };
            timeoutCol.Children.Add(_timeoutButton);
            timeoutCol.Children.Add(_timeoutPopup);

            Grid.SetColumn(timeoutCol, 2);
            row1.Children.Add(timeoutCol);
            settingsStack.Children.Add(row1);

            // Row 2: Lock Hotkey + Unlock Hotkey
            Grid row2 = new Grid();
            row2.Margin = new Thickness(0, 5, 0, 0);
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel lockHkCol = new StackPanel();
            lockHkCol.Children.Add(CreateFieldLabel("手动锁定快捷键"));
            _lockHotkeyRecorder = new HotkeyRecorderControl(_settings.GetLockHotkeySpec());
            _lockHotkeyRecorder.Margin = new Thickness(0, 3.5, 0, 0);
            _lockHotkeyRecorder.HotkeyChanged += delegate(HotkeySpec spec)
            {
                if (_isUpdatingUi) return;
                _settings.LockHotkey = spec.ToDisplayString();
                RaiseSettingsModified();
            };
            _lockHotkeyRecorder.RecordingStateChanged += OnRecorderStateChanged;
            lockHkCol.Children.Add(_lockHotkeyRecorder);
            Grid.SetColumn(lockHkCol, 0);
            row2.Children.Add(lockHkCol);

            StackPanel unlockHkCol = new StackPanel();
            unlockHkCol.Children.Add(CreateFieldLabel("一键解锁快捷键"));
            _unlockHotkeyRecorder = new HotkeyRecorderControl(_settings.GetUnlockHotkeySpec());
            _unlockHotkeyRecorder.Margin = new Thickness(0, 3.5, 0, 0);
            _unlockHotkeyRecorder.HotkeyChanged += delegate(HotkeySpec spec)
            {
                if (_isUpdatingUi) return;
                _settings.UnlockHotkey = spec.ToDisplayString();
                RaiseSettingsModified();
            };
            _unlockHotkeyRecorder.RecordingStateChanged += OnRecorderStateChanged;
            unlockHkCol.Children.Add(_unlockHotkeyRecorder);
            Grid.SetColumn(unlockHkCol, 2);
            row2.Children.Add(unlockHkCol);
            settingsStack.Children.Add(row2);

            Border dividerAfterHotkeys = CreateHairlineDivider();
            dividerAfterHotkeys.Margin = new Thickness(0, 6, 0, 0);
            settingsStack.Children.Add(dividerAfterHotkeys);

            // Compact toggles for Overlay & Launch at Startup
            _showOverlayToggle = new WarmToggleSwitch(_settings.ShowLockOverlay, Theme.Accent);
            _showOverlayToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.ShowLockOverlay = val;
                RaiseSettingsModified();
            };
            settingsStack.Children.Add(CreateCompactToggleRow("锁定后显示角落解锁胶囊", _showOverlayToggle, new Thickness(0, 4, 0, 3)));

            _startupToggle = new WarmToggleSwitch(_settings.LaunchAtStartup, Theme.ActiveGreen);
            _startupToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.LaunchAtStartup = val;
                Action<bool> handler = StartupToggleChanged;
                if (handler != null) handler(val);
                RaiseSettingsModified();
            };
            settingsStack.Children.Add(CreateCompactToggleRow("开机自动启动（静默驻留托盘）", _startupToggle, new Thickness(0, 2, 0, 0)));

            // Evidence & Log section (merged into the settings card to save vertical space)
            Border evDivider = CreateHairlineDivider();
            evDivider.Margin = new Thickness(0, 7, 0, 0);
            settingsStack.Children.Add(evDivider);

            TextBlock evTitle = CreateSectionTitle("留证与日志");
            evTitle.Margin = new Thickness(0, 4, 0, 0);
            settingsStack.Children.Add(evTitle);

            _photoToggle = new WarmToggleSwitch(_settings.PhotoOnLock, Theme.Accent);
            _photoToggle.Toggled += delegate(bool val)
            {
                if (_isUpdatingUi) return;
                _settings.PhotoOnLock = val;
                RaiseSettingsModified();
            };
            settingsStack.Children.Add(CreateCompactToggleRow("锁定时拍照留证 · 仅存本机、不联网", _photoToggle, new Thickness(0, 3, 0, 3)));

            Grid photoActions = new Grid();
            photoActions.Margin = new Thickness(0, 2, 0, 0);
            photoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            photoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            photoActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border openPhotosBtn = CreateSmallButton("打开照片目录");
            openPhotosBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                OpenPhotosFolder();
            };
            Grid.SetColumn(openPhotosBtn, 0);
            photoActions.Children.Add(openPhotosBtn);

            Border clearPhotosBtn = CreateSmallButton("清空照片");
            clearPhotosBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                Action handler = ClearPhotosRequested;
                if (handler != null) handler();
            };
            Grid.SetColumn(clearPhotosBtn, 2);
            photoActions.Children.Add(clearPhotosBtn);
            settingsStack.Children.Add(photoActions);

            Border logDivider = CreateHairlineDivider();
            logDivider.Margin = new Thickness(0, 4, 0, 4);
            settingsStack.Children.Add(logDivider);

            Grid logActions = new Grid();
            logActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            logActions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border openLogBtn = CreateSmallButton("打开日志文件夹");
            openLogBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                OpenLogFolder();
            };
            Grid.SetColumn(openLogBtn, 0);
            logActions.Children.Add(openLogBtn);

            Border viewLogBtn = CreateSmallButton("查看最近日志");
            viewLogBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                OpenLogViewer();
            };
            Grid.SetColumn(viewLogBtn, 2);
            logActions.Children.Add(viewLogBtn);
            settingsStack.Children.Add(logActions);

            _settingsCard.Child = settingsStack;
            _contentStack.Children.Add(_settingsCard);

            // Footer reassurance text
            _footerText = new TextBlock();
            _footerText.Text = "Ctrl + Alt + Del 随时可强制脱困 · 离线运行 · 不记录按键与口令";
            _footerText.FontFamily = Theme.MainFont;
            _footerText.FontSize = 10.6;
            _footerText.Foreground = Theme.TextMuted;
            _footerText.HorizontalAlignment = HorizontalAlignment.Center;
            _footerText.TextAlignment = TextAlignment.Center;
            _footerText.FontSize = 10.2;
            _footerText.Margin = new Thickness(0, 0, 0, 0);
            _contentStack.Children.Add(_footerText);

            scroller.Content = _contentStack;
            rootDock.Children.Add(scroller);

            _windowShell.Child = rootDock;
            outerFrame.Child = _windowShell;
            Content = outerFrame;

            UpdateSensitivityEnabledOpacity();
            UpdateHoldKeyEnabledOpacity();

            SourceInitialized += OnSourceInitialized;
            Closing += OnWindowClosing;
        }

        private Border BuildHeaderBar()
        {
            Border bar = new Border();
            bar.Height = 34;
            bar.Padding = new Thickness(16, 4, 10, 2);
            bar.Background = Brushes.Transparent;

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brand = new StackPanel();
            brand.Orientation = Orientation.Horizontal;
            brand.VerticalAlignment = VerticalAlignment.Center;

            Border miniPaw = new Border();
            miniPaw.Width = 22;
            miniPaw.Height = 22;
            miniPaw.CornerRadius = new CornerRadius(7);
            miniPaw.Background = Theme.AccentSoft;
            miniPaw.BorderBrush = Theme.AccentBorder;
            miniPaw.BorderThickness = new Thickness(1);
            miniPaw.Child = Theme.CreateCatPawVector(13, Theme.Accent);
            brand.Children.Add(miniPaw);

            TextBlock title = new TextBlock();
            title.Text = "CatPawLock";
            title.FontFamily = Theme.MainFont;
            title.FontSize = 13.5;
            title.FontWeight = FontWeights.SemiBold;
            title.Foreground = Theme.TextPrimary;
            title.VerticalAlignment = VerticalAlignment.Center;
            title.Margin = new Thickness(8, 0, 0, 0);
            brand.Children.Add(title);

            Border subTag = new Border();
            subTag.Background = Theme.SubtleFill;
            subTag.CornerRadius = new CornerRadius(6);
            subTag.Padding = new Thickness(6, 1.5, 6, 1.5);
            subTag.Margin = new Thickness(7, 0, 0, 0);
            subTag.VerticalAlignment = VerticalAlignment.Center;
            TextBlock subTagTxt = new TextBlock();
            subTagTxt.Text = "防猫踩键 · v" + AppInfo.Version;
            subTagTxt.FontFamily = Theme.MainFont;
            subTagTxt.FontSize = 10.5;
            subTagTxt.Foreground = Theme.TextSecondary;
            subTag.Child = subTagTxt;
            brand.Children.Add(subTag);

            Grid.SetColumn(brand, 0);
            grid.Children.Add(brand);

            StackPanel winButtons = new StackPanel();
            winButtons.Orientation = Orientation.Horizontal;
            winButtons.VerticalAlignment = VerticalAlignment.Center;

            Border minBtn = CreateHeaderIconButton(Theme.CreateMinimizeIcon(13, Theme.TextSecondary), "最小化到系统托盘");
            minBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                HideToTray();
            };
            winButtons.Children.Add(minBtn);

            Border closeBtn = CreateHeaderIconButton(Theme.CreateCloseIcon(12, Theme.TextSecondary), "隐藏到托盘（托盘右键可退出）");
            closeBtn.Margin = new Thickness(4, 0, 0, 0);
            closeBtn.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                HideToTray();
            };
            winButtons.Children.Add(closeBtn);

            Grid.SetColumn(winButtons, 1);
            grid.Children.Add(winButtons);

            bar.Child = grid;
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
                {
                    try { DragMove(); } catch { }
                }
            };

            return bar;
        }

        private static Border CreateHeaderIconButton(UIElement icon, string tooltip)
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

        private Popup BuildTimeoutPopup()
        {
            Popup popup = new Popup();
            popup.PlacementTarget = _timeoutButton;
            popup.Placement = PlacementMode.Bottom;
            popup.StaysOpen = false;
            popup.AllowsTransparency = true;
            popup.VerticalOffset = 4;

            Border panel = new Border();
            panel.Background = Theme.CardBg;
            panel.BorderBrush = Theme.BorderBrush;
            panel.BorderThickness = new Thickness(1);
            panel.CornerRadius = new CornerRadius(10);
            panel.Padding = new Thickness(4);
            panel.Width = 178;
            panel.Effect = new DropShadowEffect
            {
                Color = Theme.ShadowColor,
                BlurRadius = 12,
                ShadowDepth = 3,
                Opacity = 0.12
            };

            StackPanel items = new StackPanel();
            int[] values = new int[] { 0, 5, 15, 30 };
            for (int i = 0; i < values.Length; i++)
            {
                int minutes = values[i];
                Border item = new Border();
                item.Height = 30;
                item.CornerRadius = new CornerRadius(7);
                item.Padding = new Thickness(10, 0, 10, 0);
                item.Cursor = Cursors.Hand;
                item.Background = Brushes.Transparent;

                TextBlock txt = new TextBlock();
                txt.Text = FormatTimeoutLabel(minutes);
                txt.FontFamily = Theme.MainFont;
                txt.FontSize = 12;
                txt.Foreground = Theme.TextPrimary;
                txt.VerticalAlignment = VerticalAlignment.Center;
                item.Child = txt;

                item.MouseEnter += delegate { item.Background = Theme.AccentSoft; };
                item.MouseLeave += delegate { item.Background = Brushes.Transparent; };
                item.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    _settings.AutoUnlockMinutes = minutes;
                    _timeoutValueText.Text = FormatTimeoutLabel(minutes);
                    popup.IsOpen = false;
                    RaiseSettingsModified();
                };

                items.Children.Add(item);
            }

            panel.Child = items;
            popup.Child = panel;
            return popup;
        }

        private static string FormatTimeoutLabel(int minutes)
        {
            if (minutes <= 0) return "关闭";
            return string.Format("{0} 分钟后自动解锁", minutes);
        }

        private static Border CreateCard(Thickness padding, Thickness margin)
        {
            Border card = new Border();
            card.Background = Theme.CardBg;
            card.BorderBrush = Theme.BorderBrush;
            card.BorderThickness = new Thickness(1);
            card.CornerRadius = new CornerRadius(16);
            card.Padding = padding;
            card.Margin = margin;
            card.SnapsToDevicePixels = true;
            return card;
        }

        private static TextBlock CreateSectionTitle(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = Theme.MainFont;
            tb.FontSize = 13;
            tb.FontWeight = FontWeights.SemiBold;
            tb.Foreground = Theme.TextPrimary;
            return tb;
        }

        private static TextBlock CreateFieldLabel(string text)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.FontFamily = Theme.MainFont;
            tb.FontSize = 11.5;
            tb.Foreground = Theme.TextSecondary;
            return tb;
        }

        private static Border CreateHairlineDivider()
        {
            Border line = new Border();
            line.Height = 1;
            line.Background = Theme.DividerBrush;
            return line;
        }

        private static Grid CreateToggleRow(UIElement icon, string title, string subtitle, WarmToggleSwitch toggle, Thickness margin)
        {
            Grid row = new Grid();
            row.Margin = margin;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconBox = new Border();
            iconBox.Width = 26;
            iconBox.Height = 26;
            iconBox.CornerRadius = new CornerRadius(8);
            iconBox.Background = Theme.WindowBg;
            iconBox.VerticalAlignment = VerticalAlignment.Center;
            iconBox.Margin = new Thickness(0, 0, 10, 0);
            iconBox.Child = icon;
            Grid.SetColumn(iconBox, 0);
            row.Children.Add(iconBox);

            StackPanel textCol = new StackPanel();
            textCol.VerticalAlignment = VerticalAlignment.Center;

            TextBlock titleTb = new TextBlock();
            titleTb.Text = title;
            titleTb.FontFamily = Theme.MainFont;
            titleTb.FontSize = 12.8;
            titleTb.FontWeight = FontWeights.Medium;
            titleTb.Foreground = Theme.TextPrimary;
            textCol.Children.Add(titleTb);

            TextBlock subTb = new TextBlock();
            subTb.Text = subtitle;
            subTb.FontFamily = Theme.MainFont;
            subTb.FontSize = 11;
            subTb.Foreground = Theme.TextSecondary;
            subTb.Margin = new Thickness(0, 1.5, 0, 0);
            textCol.Children.Add(subTb);

            Grid.SetColumn(textCol, 1);
            row.Children.Add(textCol);

            Grid.SetColumn(toggle, 2);
            row.Children.Add(toggle);

            return row;
        }

        private static Grid CreateCompactToggleRow(string title, WarmToggleSwitch toggle, Thickness margin)
        {
            Grid row = new Grid();
            row.Margin = margin;
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock titleTb = new TextBlock();
            titleTb.Text = title;
            titleTb.FontFamily = Theme.MainFont;
            titleTb.FontSize = 12.3;
            titleTb.Foreground = Theme.TextPrimary;
            titleTb.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(titleTb, 0);
            row.Children.Add(titleTb);

            Grid.SetColumn(toggle, 1);
            row.Children.Add(toggle);

            return row;
        }

        private static Border CreateSmallButton(string text)
        {
            Border btn = new Border();
            btn.Height = 30;
            btn.CornerRadius = new CornerRadius(9);
            btn.Background = Theme.SubtleFill;
            btn.BorderBrush = Theme.BorderBrush;
            btn.BorderThickness = new Thickness(1);
            btn.Padding = new Thickness(12, 0, 12, 0);
            btn.Cursor = Cursors.Hand;
            btn.SnapsToDevicePixels = true;

            TextBlock txt = new TextBlock();
            txt.Text = text;
            txt.FontFamily = Theme.MainFont;
            txt.FontSize = 12;
            txt.Foreground = Theme.TextPrimary;
            txt.HorizontalAlignment = HorizontalAlignment.Center;
            txt.VerticalAlignment = VerticalAlignment.Center;
            txt.TextTrimming = TextTrimming.CharacterEllipsis;
            btn.Child = txt;

            btn.MouseEnter += delegate { btn.Background = Theme.AccentSoft; };
            btn.MouseLeave += delegate { btn.Background = Theme.SubtleFill; };
            return btn;
        }

        private void OpenPhotosFolder()
        {
            string dir = PhotoService.DefaultDirectory;
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch
            {
            }
        }

        private void OpenLogFolder()
        {
            string dir = LogService.DefaultDirectory;
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch
            {
            }
        }

        private void OpenLogViewer()
        {
            if (_demoMode)
            {
                return;
            }
            LogViewerWindow viewer = new LogViewerWindow(LogService.CreateDefault());
            viewer.Show();
            viewer.Activate();
        }

        private void OnPassphraseTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdatingUi) return;

            string err;
            string normalized = UnlockPassphraseMatcher.NormalizeAndValidate(_passphraseInput.Text, out err);
            if (normalized != null)
            {
                _settings.UnlockPassphrase = normalized;
                _passphraseHint.Text = "已生效";
                _passphraseHint.Foreground = Theme.ActiveGreen;
                _passphraseBoxBorder.BorderBrush = _passphraseInput.IsFocused ? Theme.Accent : Theme.BorderBrush;
                RaiseSettingsModified();
            }
            else
            {
                _passphraseHint.Text = err;
                _passphraseHint.Foreground = Theme.LockedOrange;
                _passphraseBoxBorder.BorderBrush = Theme.LockedOrange;
            }
        }

        private void OnPassphraseLostFocus(object sender, RoutedEventArgs e)
        {
            string err;
            string normalized = UnlockPassphraseMatcher.NormalizeAndValidate(_passphraseInput.Text, out err);
            if (normalized == null)
            {
                _isUpdatingUi = true;
                _passphraseInput.Text = _settings.UnlockPassphrase;
                _isUpdatingUi = false;
            }
            else if (!string.Equals(_passphraseInput.Text, normalized, StringComparison.Ordinal))
            {
                _isUpdatingUi = true;
                _passphraseInput.Text = normalized;
                _isUpdatingUi = false;
            }

            _passphraseHint.Text = "2–10位字母/数字";
            _passphraseHint.Foreground = Theme.TextMuted;
            _passphraseBoxBorder.BorderBrush = Theme.BorderBrush;
        }

        private void OnRecorderStateChanged(bool recording)
        {
            Action<bool> handler = HotkeyRecordingChanged;
            if (handler != null) handler(recording);
        }

        private void UpdateSensitivityEnabledOpacity()
        {
            double op = _settings.AutoDetectEnabled ? 1.0 : 0.45;
            _sensitivityPill.Opacity = op;
            _sensitivityPill.IsEnabled = _settings.AutoDetectEnabled;
            _sensitivityRuleText.Opacity = op;
        }

        private void UpdateHoldKeyEnabledOpacity()
        {
            double op = _settings.HoldKeyEnabled ? 1.0 : 0.45;
            _holdKeyStepper.Opacity = op;
            _holdKeyStepper.IsEnabled = _settings.HoldKeyEnabled;
            _holdKeySubtitle.Opacity = op;
        }

        public void SyncSettingsToUi()
        {
            _isUpdatingUi = true;
            try
            {
                _autoDetectToggle.SetChecked(_settings.AutoDetectEnabled, false, false);
                _sensitivityPill.SelectIndex((int)_settings.Sensitivity, false);
                _sensitivityRuleText.Text = SensitivityProfile.FromLevel(_settings.Sensitivity).ShortRuleText;
                _lockTouchpadToggle.SetChecked(_settings.LockTouchpad, false, false);
                _lockMouseToggle.SetChecked(_settings.LockMouse, false, false);
                _passphraseInput.Text = _settings.UnlockPassphrase;
                _timeoutValueText.Text = FormatTimeoutLabel(_settings.AutoUnlockMinutes);
                _lockHotkeyRecorder.Hotkey = _settings.GetLockHotkeySpec();
                _unlockHotkeyRecorder.Hotkey = _settings.GetUnlockHotkeySpec();
                _showOverlayToggle.SetChecked(_settings.ShowLockOverlay, false, false);
                _startupToggle.SetChecked(_settings.LaunchAtStartup, false, false);
                _holdKeyToggle.SetChecked(_settings.HoldKeyEnabled, false, false);
                _holdKeyStepper.Value = _settings.HoldKeySeconds;
                _photoToggle.SetChecked(_settings.PhotoOnLock, false, false);
                UpdateSensitivityEnabledOpacity();
                UpdateHoldKeyEnabledOpacity();
            }
            finally
            {
                _isUpdatingUi = false;
            }
        }

        public void UpdateGuardState(GuardStateSnapshot snapshot)
        {
            _countText.Text = string.Format("今日已拦住 {0} 次踩键", snapshot.TodayBlockedCount);

            if (snapshot.IsLocked)
            {
                _heroBadge.Background = Theme.LockedOrangeSoft;
                _heroBadge.BorderBrush = Theme.LockedOrangeBorder;
                _heroBadge.Child = Theme.CreateCatPawVector(24, Theme.LockedOrange);

                _heroTitle.Text = "键盘已锁住";
                _countPill.Background = Theme.LockedOrangeSoft;
                _countPill.BorderBrush = Theme.LockedOrangeBorder;
                _countDot.Fill = Theme.LockedOrange;
                _countText.Foreground = Theme.LockedOrange;

                _pauseLinkPill.Visibility = Visibility.Collapsed;

                _primaryActionButton.SetVisualStyle(
                    "解除锁定",
                    Theme.ActiveGreen,
                    Theme.ActiveGreenHover,
                    Theme.ActiveGreenHover,
                    Theme.White);
            }
            else if (!snapshot.AutoDetectEnabled || snapshot.IsPaused)
            {
                _heroBadge.Background = Theme.PausedTaupeSoft;
                _heroBadge.BorderBrush = Theme.PausedTaupeBorder;
                _heroBadge.Child = Theme.CreateCatPawVector(24, Theme.PausedTaupe);

                _heroTitle.Text = snapshot.IsPaused ? "已暂停监测" : "手动守护模式";
                _countPill.Background = Theme.PausedTaupeSoft;
                _countPill.BorderBrush = Theme.PausedTaupeBorder;
                _countDot.Fill = Theme.PausedTaupe;
                _countText.Foreground = Theme.PausedTaupe;

                _pauseLinkPill.Visibility = snapshot.AutoDetectEnabled ? Visibility.Visible : Visibility.Collapsed;
                _pauseLinkText.Text = "恢复监测";

                _primaryActionButton.SetVisualStyle(
                    "立即锁住键盘",
                    Theme.Accent,
                    Theme.AccentHover,
                    Theme.AccentPressed,
                    Theme.White);
            }
            else
            {
                _heroBadge.Background = Theme.ActiveGreenSoft;
                _heroBadge.BorderBrush = Theme.ActiveGreenBorder;
                _heroBadge.Child = Theme.CreateCatPawVector(24, Theme.ActiveGreen);

                _heroTitle.Text = "肉垫监测中";
                _countPill.Background = Theme.ActiveGreenSoft;
                _countPill.BorderBrush = Theme.ActiveGreenBorder;
                _countDot.Fill = Theme.ActiveGreen;
                _countText.Foreground = Theme.ActiveGreen;

                _pauseLinkPill.Visibility = Visibility.Visible;
                _pauseLinkText.Text = "临时暂停";

                _primaryActionButton.SetVisualStyle(
                    "立即锁住键盘",
                    Theme.Accent,
                    Theme.AccentHover,
                    Theme.AccentPressed,
                    Theme.White);
            }
        }

        public void UpdatePointerStatus(PointerDeviceSummary summary)
        {
            if (summary == null) return;
            _pointerStatusText.Text = summary.StatusText;
            _pointerStatusDot.Fill = summary.HasTouchpad ? Theme.ActiveGreen : Theme.Accent;
        }

        public void ShowAndActivate()
        {
            if (!IsVisible)
            {
                Show();
            }
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
        }

        public void HideToTray()
        {
            if (_demoMode)
            {
                return;
            }
            Hide();
        }

        public void AllowRealClose()
        {
            _allowRealClose = true;
        }

        private void RaiseSettingsModified()
        {
            Action handler = SettingsModified;
            if (handler != null) handler();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            HwndSource source = PresentationSource.FromVisual(this) as HwndSource;
            if (source != null)
            {
                source.AddHook(WndProc);
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_wakeWindowMessage != 0 && msg == (int)_wakeWindowMessage)
            {
                ShowAndActivate();
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowRealClose && !_demoMode)
            {
                e.Cancel = true;
                HideToTray();
            }
        }

        /// <summary>
        /// Programmatic geometry audit used during visual self-verification to confirm centering,
        /// non-overlap, and zero text truncation.
        /// </summary>
        public List<string> RunGeometryAudit()
        {
            UpdateLayout();
            List<string> report = new List<string>();

            Rect shellBounds = GetBoundsRelativeTo(_windowShell, _windowShell);
            report.Add(string.Format("Shell={0:F1}x{1:F1}", shellBounds.Width, shellBounds.Height));

            CheckHorizontalCenter("HeroBadge", _heroBadge, _heroCard, report);
            CheckHorizontalCenter("HeroTitle", _heroTitle, _heroCard, report);
            CheckHorizontalCenter("PrimaryButtonLabel", _primaryActionButton.LabelElement, _primaryActionButton, report);
            CheckHorizontalCenter("FooterText", _footerText, _windowShell, report);

            for (int i = 0; i < _sensitivityPill.SegmentContainers.Count; i++)
            {
                CheckHorizontalCenter(
                    string.Format("SensitivitySegment[{0}]", i),
                    _sensitivityPill.SegmentLabels[i],
                    _sensitivityPill.SegmentContainers[i],
                    report);
            }

            // Verify cards are stacked cleanly without overlap
            Border[] cards = new Border[] { _heroCard, _autoDetectCard, _scopeCard, _settingsCard };
            double prevBottom = -1.0;
            for (int i = 0; i < cards.Length; i++)
            {
                Rect r = GetBoundsRelativeTo(cards[i], _windowShell);
                bool overlap = prevBottom > 0 && r.Top < prevBottom - 0.5;
                report.Add(string.Format("Card[{0}]: top={1:F1}, bottom={2:F1}, overlap={3}", i, r.Top, r.Bottom, overlap));
                prevBottom = r.Bottom;
            }

            // Check footer fits inside shell without clipping
            Rect footerRect = GetBoundsRelativeTo(_footerText, _windowShell);
            bool footerClipped = footerRect.Bottom > shellBounds.Height + 0.5 || footerRect.Right > shellBounds.Width + 0.5;
            report.Add(string.Format("FooterBounds: right={0:F1}/{1:F1}, bottom={2:F1}/{3:F1}, clipped={4}",
                footerRect.Right, shellBounds.Width, footerRect.Bottom, shellBounds.Height, footerClipped));

            return report;
        }

        private static Rect GetBoundsRelativeTo(FrameworkElement element, Visual ancestor)
        {
            Point topLeft = element.TransformToAncestor(ancestor).Transform(new Point(0, 0));
            return new Rect(topLeft, new Size(element.ActualWidth, element.ActualHeight));
        }

        private static void CheckHorizontalCenter(string name, FrameworkElement child, FrameworkElement container, List<string> report)
        {
            Rect childRect = GetBoundsRelativeTo(child, container);
            double childCenter = childRect.Left + childRect.Width * 0.5;
            double containerCenter = container.ActualWidth * 0.5;
            double delta = Math.Abs(childCenter - containerCenter);
            bool ok = delta <= 1.2;
            report.Add(string.Format("CenterCheck[{0}]: childCx={1:F2}, containerCx={2:F2}, delta={3:F2}px, pass={4}",
                name, childCenter, containerCenter, delta, ok));
        }
    }
}
