using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using CatPawLock.Core;

namespace CatPawLock.UI
{
    internal sealed class WarmToggleSwitch : Border
    {
        private readonly Border _track;
        private readonly Border _thumb;
        private readonly TranslateTransform _thumbTransform;
        private bool _isChecked;
        private Brush _activeBrush;

        public event Action<bool> Toggled;

        public WarmToggleSwitch(bool initialValue, Brush activeBrush)
        {
            _isChecked = initialValue;
            _activeBrush = activeBrush ?? Theme.Accent;

            Width = 40;
            Height = 22;
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Center;
            SnapsToDevicePixels = true;

            _track = new Border();
            _track.Width = 40;
            _track.Height = 22;
            _track.CornerRadius = new CornerRadius(11);
            _track.Background = _isChecked ? _activeBrush : Theme.ToggleOff;

            _thumbTransform = new TranslateTransform(_isChecked ? 18 : 0, 0);

            _thumb = new Border();
            _thumb.Width = 16;
            _thumb.Height = 16;
            _thumb.CornerRadius = new CornerRadius(8);
            _thumb.Background = Theme.White;
            _thumb.HorizontalAlignment = HorizontalAlignment.Left;
            _thumb.VerticalAlignment = VerticalAlignment.Center;
            _thumb.Margin = new Thickness(3, 0, 0, 0);
            _thumb.RenderTransform = _thumbTransform;
            _thumb.Effect = new DropShadowEffect
            {
                Color = Theme.ShadowColor,
                BlurRadius = 4,
                ShadowDepth = 1,
                Opacity = 0.16
            };

            _track.Child = _thumb;
            Child = _track;

            MouseLeftButtonUp += OnClicked;
        }

        public bool IsChecked
        {
            get { return _isChecked; }
            set { SetChecked(value, false, false); }
        }

        public void SetChecked(bool value, bool animate, bool raiseEvent)
        {
            if (_isChecked == value)
            {
                return;
            }

            _isChecked = value;
            _track.Background = _isChecked ? _activeBrush : Theme.ToggleOff;

            double targetX = _isChecked ? 18.0 : 0.0;
            if (animate)
            {
                DoubleAnimation anim = new DoubleAnimation(targetX, TimeSpan.FromMilliseconds(150));
                anim.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                _thumbTransform.BeginAnimation(TranslateTransform.XProperty, anim);
            }
            else
            {
                _thumbTransform.BeginAnimation(TranslateTransform.XProperty, null);
                _thumbTransform.X = targetX;
            }

            if (raiseEvent)
            {
                Action<bool> handler = Toggled;
                if (handler != null)
                {
                    handler(_isChecked);
                }
            }
        }

        private void OnClicked(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            SetChecked(!_isChecked, true, true);
        }
    }

    internal sealed class SegmentedPillSelector : Border
    {
        private readonly List<Border> _segments = new List<Border>();
        private readonly List<TextBlock> _labels = new List<TextBlock>();
        private int _selectedIndex;

        public event Action<int> SelectionChanged;

        public SegmentedPillSelector(string[] items, int initialIndex)
        {
            Background = Theme.SubtleFill;
            CornerRadius = new CornerRadius(11);
            Padding = new Thickness(3);
            BorderBrush = Theme.DividerBrush;
            BorderThickness = new Thickness(1);
            SnapsToDevicePixels = true;

            UniformGrid grid = new UniformGrid();
            grid.Rows = 1;
            grid.Columns = items.Length;

            for (int i = 0; i < items.Length; i++)
            {
                int index = i;
                Border seg = new Border();
                seg.CornerRadius = new CornerRadius(8);
                seg.Height = 27;
                seg.Cursor = Cursors.Hand;
                seg.Background = Brushes.Transparent;
                seg.BorderThickness = new Thickness(1);
                seg.BorderBrush = Brushes.Transparent;

                TextBlock txt = new TextBlock();
                txt.Text = items[i];
                txt.FontFamily = Theme.MainFont;
                txt.FontSize = 12.5;
                txt.HorizontalAlignment = HorizontalAlignment.Center;
                txt.VerticalAlignment = VerticalAlignment.Center;
                txt.TextAlignment = TextAlignment.Center;

                seg.Child = txt;
                seg.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e)
                {
                    e.Handled = true;
                    SelectIndex(index, true);
                };

                _segments.Add(seg);
                _labels.Add(txt);
                grid.Children.Add(seg);
            }

            Child = grid;
            _selectedIndex = -1;
            SelectIndex(initialIndex, false);
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set { SelectIndex(value, false); }
        }

        public IList<Border> SegmentContainers
        {
            get { return _segments; }
        }

        public IList<TextBlock> SegmentLabels
        {
            get { return _labels; }
        }

        public void SelectIndex(int index, bool raiseEvent)
        {
            if (index < 0 || index >= _segments.Count)
            {
                return;
            }

            bool changed = (_selectedIndex != index);
            _selectedIndex = index;

            for (int i = 0; i < _segments.Count; i++)
            {
                bool active = (i == _selectedIndex);
                _segments[i].Background = active ? Theme.CardBg : Brushes.Transparent;
                _segments[i].BorderBrush = active ? Theme.BorderBrush : Brushes.Transparent;
                _segments[i].Effect = active
                    ? new DropShadowEffect
                    {
                        Color = Theme.ShadowColor,
                        BlurRadius = 6,
                        ShadowDepth = 1,
                        Opacity = 0.08
                    }
                    : null;

                _labels[i].Foreground = active ? Theme.TextPrimary : Theme.TextSecondary;
                _labels[i].FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
            }

            if (changed && raiseEvent)
            {
                Action<int> handler = SelectionChanged;
                if (handler != null)
                {
                    handler(_selectedIndex);
                }
            }
        }
    }

    internal sealed class HotkeyRecorderControl : Border
    {
        private readonly TextBlock _text;
        private HotkeySpec _hotkey;
        private bool _isRecording;

        public event Action<HotkeySpec> HotkeyChanged;
        public event Action<bool> RecordingStateChanged;

        public HotkeyRecorderControl(HotkeySpec initialHotkey)
        {
            _hotkey = initialHotkey ?? HotkeySpec.DefaultLock();

            Height = 26;
            CornerRadius = new CornerRadius(8.5);
            Background = Theme.WindowBg;
            BorderBrush = Theme.BorderBrush;
            BorderThickness = new Thickness(1);
            Padding = new Thickness(10, 0, 10, 0);
            Cursor = Cursors.Hand;
            Focusable = true;
            FocusVisualStyle = null;
            SnapsToDevicePixels = true;

            _text = new TextBlock();
            _text.FontFamily = Theme.MainFont;
            _text.FontSize = 12;
            _text.Foreground = Theme.TextPrimary;
            _text.VerticalAlignment = VerticalAlignment.Center;
            _text.HorizontalAlignment = HorizontalAlignment.Center;
            _text.TextTrimming = TextTrimming.CharacterEllipsis;
            _text.Text = _hotkey.ToDisplayString();

            Child = _text;

            MouseLeftButtonDown += OnMouseDown;
            PreviewKeyDown += OnPreviewKeyDown;
            LostKeyboardFocus += OnLostFocus;
        }

        public HotkeySpec Hotkey
        {
            get { return _hotkey; }
            set
            {
                if (value != null && value.IsValid)
                {
                    _hotkey = value;
                    if (!_isRecording)
                    {
                        _text.Text = _hotkey.ToDisplayString();
                    }
                }
            }
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            Focus();
            Keyboard.Focus(this);
            SetRecording(true);
        }

        private void OnLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (_isRecording)
            {
                SetRecording(false);
            }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isRecording)
            {
                return;
            }

            e.Handled = true;
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            if (key == Key.Escape)
            {
                SetRecording(false);
                return;
            }

            int vk = KeyInterop.VirtualKeyFromKey(key);
            if (vk <= 0 || KeyboardLayout.IsModifierKey(vk))
            {
                return;
            }

            ModifierKeys mods = Keyboard.Modifiers;
            bool ctrl = (mods & ModifierKeys.Control) == ModifierKeys.Control;
            bool alt = (mods & ModifierKeys.Alt) == ModifierKeys.Alt;
            bool shift = (mods & ModifierKeys.Shift) == ModifierKeys.Shift;
            bool win = (mods & ModifierKeys.Windows) == ModifierKeys.Windows;

            HotkeySpec candidate = new HotkeySpec(ctrl, alt, shift, win, vk);
            if (!candidate.IsValid)
            {
                _text.Text = "需含 Ctrl/Alt/Shift";
                _text.Foreground = Theme.LockedOrange;
                return;
            }

            _hotkey = candidate;
            SetRecording(false);

            Action<HotkeySpec> handler = HotkeyChanged;
            if (handler != null)
            {
                handler(_hotkey);
            }
        }

        private void SetRecording(bool recording)
        {
            if (_isRecording == recording)
            {
                return;
            }

            _isRecording = recording;
            if (_isRecording)
            {
                Background = Theme.AccentSoft;
                BorderBrush = Theme.Accent;
                _text.Text = "请按下组合键...";
                _text.Foreground = Theme.Accent;
            }
            else
            {
                Background = Theme.WindowBg;
                BorderBrush = Theme.BorderBrush;
                _text.Text = _hotkey.ToDisplayString();
                _text.Foreground = Theme.TextPrimary;
            }

            Action<bool> handler = RecordingStateChanged;
            if (handler != null)
            {
                handler(_isRecording);
            }
        }
    }

    internal sealed class WarmButton : Border
    {
        private readonly TextBlock _label;
        private Brush _normalBrush;
        private Brush _hoverBrush;
        private Brush _pressedBrush;
        private bool _isPressed;

        public event Action Clicked;

        public WarmButton(string text, Brush normalBrush, Brush hoverBrush, Brush pressedBrush, Brush foreground)
        {
            _normalBrush = normalBrush;
            _hoverBrush = hoverBrush;
            _pressedBrush = pressedBrush;

            Height = 38;
            CornerRadius = new CornerRadius(11);
            Background = _normalBrush;
            Cursor = Cursors.Hand;
            SnapsToDevicePixels = true;

            _label = new TextBlock();
            _label.Text = text;
            _label.FontFamily = Theme.MainFont;
            _label.FontSize = 14;
            _label.FontWeight = FontWeights.SemiBold;
            _label.Foreground = foreground;
            _label.HorizontalAlignment = HorizontalAlignment.Center;
            _label.VerticalAlignment = VerticalAlignment.Center;
            _label.TextAlignment = TextAlignment.Center;

            Child = _label;

            MouseEnter += delegate { if (!_isPressed) Background = _hoverBrush; };
            MouseLeave += delegate { _isPressed = false; Background = _normalBrush; };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _isPressed = true;
                Background = _pressedBrush;
                CaptureMouse();
            };
            MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                bool wasPressed = _isPressed;
                _isPressed = false;
                if (IsMouseCaptured) ReleaseMouseCapture();
                Background = IsMouseOver ? _hoverBrush : _normalBrush;
                if (wasPressed && IsMouseOver)
                {
                    Action handler = Clicked;
                    if (handler != null) handler();
                }
            };
        }

        public TextBlock LabelElement
        {
            get { return _label; }
        }

        public void SetVisualStyle(string text, Brush normalBrush, Brush hoverBrush, Brush pressedBrush, Brush foreground)
        {
            _normalBrush = normalBrush;
            _hoverBrush = hoverBrush;
            _pressedBrush = pressedBrush;
            _label.Text = text;
            _label.Foreground = foreground;
            Background = IsMouseOver ? _hoverBrush : _normalBrush;
        }
    }

    /// <summary>
    /// Compact warm-styled integer stepper (− / value / +) with clamping, used for the
    /// hold-key timeout seconds input.
    /// </summary>
    internal sealed class WarmStepper : Border
    {
        private readonly TextBlock _valueText;
        private readonly int _min;
        private readonly int _max;
        private int _value;

        public event Action<int> ValueChanged;

        public WarmStepper(int min, int max, int initialValue)
        {
            _min = min;
            _max = max;
            _value = Clamp(initialValue);

            Height = 26;
            CornerRadius = new CornerRadius(8);
            Background = Theme.WindowBg;
            BorderBrush = Theme.BorderBrush;
            BorderThickness = new Thickness(1);
            Padding = new Thickness(3);
            SnapsToDevicePixels = true;
            HorizontalAlignment = HorizontalAlignment.Right;

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.VerticalAlignment = VerticalAlignment.Center;

            Border minus = BuildStepButton("−");
            minus.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                SetValue(_value - 1, true);
            };
            row.Children.Add(minus);

            _valueText = new TextBlock();
            _valueText.FontFamily = Theme.MainFont;
            _valueText.FontSize = 12;
            _valueText.FontWeight = FontWeights.SemiBold;
            _valueText.Foreground = Theme.TextPrimary;
            _valueText.VerticalAlignment = VerticalAlignment.Center;
            _valueText.HorizontalAlignment = HorizontalAlignment.Center;
            _valueText.MinWidth = 22;
            _valueText.TextAlignment = TextAlignment.Center;
            _valueText.Text = _value.ToString();
            row.Children.Add(_valueText);

            Border plus = BuildStepButton("+");
            plus.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                SetValue(_value + 1, true);
            };
            row.Children.Add(plus);

            Child = row;
        }

        public int Value
        {
            get { return _value; }
            set { SetValue(value, false); }
        }

        public TextBlock ValueText
        {
            get { return _valueText; }
        }

        private Border BuildStepButton(string glyph)
        {
            Border btn = new Border();
            btn.Width = 22;
            btn.Height = 18;
            btn.CornerRadius = new CornerRadius(6);
            btn.Background = Theme.SubtleFill;
            btn.Cursor = Cursors.Hand;

            TextBlock txt = new TextBlock();
            txt.Text = glyph;
            txt.FontFamily = Theme.MainFont;
            txt.FontSize = 13;
            txt.Foreground = Theme.TextSecondary;
            txt.HorizontalAlignment = HorizontalAlignment.Center;
            txt.VerticalAlignment = VerticalAlignment.Center;
            btn.Child = txt;

            btn.MouseEnter += delegate { btn.Background = Theme.AccentSoft; };
            btn.MouseLeave += delegate { btn.Background = Theme.SubtleFill; };
            return btn;
        }

        private void SetValue(int value, bool raiseEvent)
        {
            int clamped = Clamp(value);
            if (clamped == _value)
            {
                return;
            }
            _value = clamped;
            _valueText.Text = _value.ToString();

            if (raiseEvent)
            {
                Action<int> handler = ValueChanged;
                if (handler != null)
                {
                    handler(_value);
                }
            }
        }

        private int Clamp(int value)
        {
            if (value < _min) return _min;
            if (value > _max) return _max;
            return value;
        }
    }
}
