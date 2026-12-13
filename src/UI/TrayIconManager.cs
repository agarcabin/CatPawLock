using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using CatPawLock.Core;
using CatPawLock.Native;

namespace CatPawLock.UI
{
    internal sealed class TrayIconManager : IDisposable
    {
        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _openItem;
        private readonly ToolStripMenuItem _lockToggleItem;
        private readonly ToolStripMenuItem _autoDetectItem;
        private readonly ToolStripMenuItem _pauseItem;
        private readonly ToolStripMenuItem _lockTouchpadItem;
        private readonly ToolStripMenuItem _lockMouseItem;
        private readonly ToolStripMenuItem _exitItem;

        private readonly Icon _iconMonitoring;
        private readonly Icon _iconLocked;
        private readonly Icon _iconPaused;

        private bool _disposed;
        private bool _isLocked;

        public event Action OpenMainRequested;
        public event Action LockOrUnlockRequested;
        public event Action ToggleAutoDetectRequested;
        public event Action TogglePauseRequested;
        public event Action ToggleLockTouchpadRequested;
        public event Action ToggleLockMouseRequested;
        public event Action ExitRequested;

        public TrayIconManager()
        {
            _iconMonitoring = CreatePawIcon(Color.FromArgb(255, 85, 130, 107), Color.FromArgb(255, 237, 245, 240));
            _iconLocked = CreatePawIcon(Color.FromArgb(255, 200, 94, 61), Color.FromArgb(255, 252, 238, 232));
            _iconPaused = CreatePawIcon(Color.FromArgb(255, 136, 124, 112), Color.FromArgb(255, 243, 237, 229));

            _menu = new ContextMenuStrip();
            _menu.Font = new Font("Microsoft YaHei UI", 9.5f);

            _openItem = new ToolStripMenuItem("打开主界面");
            _openItem.Font = new Font(_menu.Font, FontStyle.Bold);
            _openItem.Click += delegate { Raise(OpenMainRequested); };

            _lockToggleItem = new ToolStripMenuItem("立即锁住键盘");
            _lockToggleItem.Click += delegate { Raise(LockOrUnlockRequested); };

            _autoDetectItem = new ToolStripMenuItem("自动猫爪检测");
            _autoDetectItem.Click += delegate { Raise(ToggleAutoDetectRequested); };

            _pauseItem = new ToolStripMenuItem("临时暂停监测");
            _pauseItem.Click += delegate { Raise(TogglePauseRequested); };

            _lockTouchpadItem = new ToolStripMenuItem("锁定笔记本触控板");
            _lockTouchpadItem.Click += delegate { Raise(ToggleLockTouchpadRequested); };

            _lockMouseItem = new ToolStripMenuItem("同时锁定鼠标");
            _lockMouseItem.Click += delegate { Raise(ToggleLockMouseRequested); };

            _exitItem = new ToolStripMenuItem("退出 CatPawLock");
            _exitItem.Click += delegate { Raise(ExitRequested); };

            _menu.Items.Add(_openItem);
            _menu.Items.Add(_lockToggleItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_autoDetectItem);
            _menu.Items.Add(_pauseItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_lockTouchpadItem);
            _menu.Items.Add(_lockMouseItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_exitItem);

            _notifyIcon = new NotifyIcon();
            _notifyIcon.Icon = _iconMonitoring;
            _notifyIcon.Text = "CatPawLock · 肉垫监测中";
            _notifyIcon.ContextMenuStrip = _menu;
            _notifyIcon.Visible = true;
            _notifyIcon.DoubleClick += delegate
            {
                if (_isLocked)
                {
                    Raise(LockOrUnlockRequested);
                }
                else
                {
                    Raise(OpenMainRequested);
                }
            };
        }

        public void UpdateState(GuardStateSnapshot state, AppSettings settings)
        {
            _isLocked = state.IsLocked;

            _autoDetectItem.Checked = settings.AutoDetectEnabled;
            _lockTouchpadItem.Checked = settings.LockTouchpad;
            _lockMouseItem.Checked = settings.LockMouse;
            _pauseItem.Visible = settings.AutoDetectEnabled && !state.IsLocked;
            _pauseItem.Text = state.IsPaused ? "恢复自动监测" : "临时暂停监测（游戏模式）";

            if (state.IsLocked)
            {
                _notifyIcon.Icon = _iconLocked;
                _notifyIcon.Text = "CatPawLock · 键盘已锁住（双击解锁）";
                _lockToggleItem.Text = "解除锁定";
            }
            else if (!settings.AutoDetectEnabled || state.IsPaused)
            {
                _notifyIcon.Icon = _iconPaused;
                _notifyIcon.Text = state.IsPaused ? "CatPawLock · 已暂停监测" : "CatPawLock · 手动守护模式";
                _lockToggleItem.Text = "立即锁住键盘";
            }
            else
            {
                _notifyIcon.Icon = _iconMonitoring;
                _notifyIcon.Text = string.Format("CatPawLock · 监测中（今日拦住 {0} 次）", state.TodayBlockedCount);
                _lockToggleItem.Text = "立即锁住键盘";
            }
        }

        private static Icon CreatePawIcon(Color pawColor, Color bgColor)
        {
            const int size = 32;
            using (Bitmap bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                using (SolidBrush bgBrush = new SolidBrush(bgColor))
                using (Pen borderPen = new Pen(Color.FromArgb(140, pawColor), 1.6f))
                {
                    g.FillEllipse(bgBrush, 1.5f, 1.5f, size - 3f, size - 3f);
                    g.DrawEllipse(borderPen, 1.5f, 1.5f, size - 3f, size - 3f);
                }

                using (SolidBrush pawBrush = new SolidBrush(pawColor))
                {
                    DrawToe(g, pawBrush, 8.2f, 13.8f, 2.5f, 3.2f, -22f);
                    DrawToe(g, pawBrush, 13.1f, 9.6f, 2.6f, 3.4f, -8f);
                    DrawToe(g, pawBrush, 18.9f, 9.6f, 2.6f, 3.4f, 8f);
                    DrawToe(g, pawBrush, 23.8f, 13.8f, 2.5f, 3.2f, 22f);

                    g.FillEllipse(pawBrush, 10.0f, 15.2f, 12.0f, 8.6f);
                    g.FillEllipse(pawBrush, 8.6f, 17.5f, 8.0f, 6.8f);
                    g.FillEllipse(pawBrush, 15.4f, 17.5f, 8.0f, 6.8f);
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        private static void DrawToe(Graphics g, Brush brush, float cx, float cy, float rx, float ry, float angle)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(cx, cy);
            g.RotateTransform(angle);
            g.FillEllipse(brush, -rx, -ry, rx * 2f, ry * 2f);
            g.Restore(st);
        }

        private static void Raise(Action handler)
        {
            if (handler != null) handler();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _menu.Dispose();
            _iconMonitoring.Dispose();
            _iconLocked.Dispose();
            _iconPaused.Dispose();
        }
    }
}
