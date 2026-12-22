using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using CatPawLock.Core;

namespace CatPawLock.Native
{
    public enum GuardLockSource
    {
        None = 0,
        AutoCatPaw = 1,
        ManualButtonOrTray = 2,
        ManualHotkey = 3
    }

    public enum UnlockMethod
    {
        GlobalHotkey = 0,
        Passphrase = 1,
        AutoTimeout = 2,
        TrayMenu = 3,
        Capsule = 4,
        MainButton = 5
    }

    public sealed class GuardStateSnapshot
    {
        public bool IsLocked { get; set; }
        public bool IsPaused { get; set; }
        public bool AutoDetectEnabled { get; set; }
        public GuardLockSource LockSource { get; set; }
        public string LastTriggerNote { get; set; }
        public int PassphraseMatchedLength { get; set; }
        public int PassphraseTargetLength { get; set; }
        public int TodayBlockedCount { get; set; }
        public DateTime? AutoUnlockAt { get; set; }
    }

    public sealed class InputGuardService : IDisposable
    {
        private readonly Dispatcher _dispatcher;
        private readonly DetectionEngine _engine;
        private readonly UnlockPassphraseMatcher _passphraseMatcher;
        private readonly PointerDeviceTracker _pointerTracker;
        private readonly DispatcherTimer _maintenanceTimer;
        private readonly LogService _logger;
        private readonly PhotoService _photoService;

        private readonly NativeMethods.LowLevelHookProc _keyboardProcDelegate;
        private readonly NativeMethods.LowLevelHookProc _mouseProcDelegate;

        private IntPtr _keyboardHook = IntPtr.Zero;
        private IntPtr _mouseHook = IntPtr.Zero;

        private AppSettings _settings;
        private HotkeySpec _lockHotkey;
        private HotkeySpec _unlockHotkey;

        private bool _isLocked;
        private bool _isPaused;
        private bool _suppressHotkeysForRecording;
        private GuardLockSource _lockSource;
        private string _lastTriggerNote;
        private string _lockReasonCategory;
        private DateTime? _lockedAt;
        private DateTime? _autoUnlockAt;

        // Track modifiers directly from LL hook so swallowed keys while locked still support unlock hotkeys
        private bool _ctrlLeftDown;
        private bool _ctrlRightDown;
        private bool _altLeftDown;
        private bool _altRightDown;
        private bool _shiftLeftDown;
        private bool _shiftRightDown;
        private bool _winLeftDown;
        private bool _winRightDown;

        // Track pressed non-modifier keys while locked to ignore key auto-repeat during passphrase typing
        private readonly HashSet<int> _lockedDownKeys = new HashSet<int>();
        private bool _disposed;

        public event Action<GuardStateSnapshot> StateChanged;
        public event Action<int, int> PassphraseProgressChanged;
        public event Action<PointerDeviceSummary> PointerStatusChanged;
        public event Action TodayCountChanged;

        public InputGuardService(Dispatcher dispatcher, AppSettings settings, LogService logger = null, PhotoService photoService = null)
        {
            _dispatcher = dispatcher;
            _settings = settings;
            _logger = logger;
            _photoService = photoService;
            _engine = new DetectionEngine(settings);
            _passphraseMatcher = new UnlockPassphraseMatcher(settings.UnlockPassphrase);
            _pointerTracker = new PointerDeviceTracker();
            _pointerTracker.StatusChanged += OnPointerTrackerStatusChanged;

            _lockHotkey = settings.GetLockHotkeySpec();
            _unlockHotkey = settings.GetUnlockHotkeySpec();
            _lastTriggerNote = string.Empty;
            _lockReasonCategory = string.Empty;

            _keyboardProcDelegate = KeyboardHookCallback;
            _mouseProcDelegate = MouseHookCallback;

            _maintenanceTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher);
            _maintenanceTimer.Interval = TimeSpan.FromMilliseconds(500);
            _maintenanceTimer.Tick += OnMaintenanceTick;
        }

        public bool IsLocked
        {
            get { return _isLocked; }
        }

        public bool IsPaused
        {
            get { return _isPaused; }
        }

        public bool SuppressHotkeysForRecording
        {
            get { return _suppressHotkeysForRecording; }
            set { _suppressHotkeysForRecording = value; }
        }

        public PointerDeviceSummary GetPointerSummary()
        {
            return _pointerTracker.GetSummary();
        }

        public void Start(bool installGlobalHooks)
        {
            _pointerTracker.Start(installGlobalHooks);

            if (!installGlobalHooks)
            {
                return;
            }

            IntPtr moduleHandle = GetCurrentModuleHandle();
            if (_keyboardHook == IntPtr.Zero)
            {
                _keyboardHook = NativeMethods.SetWindowsHookEx(
                    NativeMethods.WH_KEYBOARD_LL,
                    _keyboardProcDelegate,
                    moduleHandle,
                    0);
            }
            if (_mouseHook == IntPtr.Zero)
            {
                _mouseHook = NativeMethods.SetWindowsHookEx(
                    NativeMethods.WH_MOUSE_LL,
                    _mouseProcDelegate,
                    moduleHandle,
                    0);
            }

            _maintenanceTimer.Start();
            EmitStateChanged();
        }

        public void ApplySettings(AppSettings settings)
        {
            _settings = settings;
            _engine.ApplySettings(settings);
            _passphraseMatcher.SetPassphrase(settings.UnlockPassphrase);
            _lockHotkey = settings.GetLockHotkeySpec();
            _unlockHotkey = settings.GetUnlockHotkeySpec();

            if (_isLocked)
            {
                UpdateAutoUnlockDeadline();
            }

            EmitStateChanged();
        }

        public void SetPaused(bool paused)
        {
            if (_isPaused == paused)
            {
                return;
            }
            _isPaused = paused;
            _engine.Paused = paused;
            EmitStateChanged();
        }

        public void Lock(GuardLockSource source, string triggerNote, int triggerVk)
        {
            LockInternal(source, PawTriggerReason.None, triggerNote, triggerVk);
        }

        public void Lock(GuardLockSource source, PawTriggerReason reason, string triggerNote, int triggerVk)
        {
            LockInternal(source, reason, triggerNote, triggerVk);
        }

        public void Lock(GuardLockSource source, string triggerNote)
        {
            LockInternal(source, PawTriggerReason.None, triggerNote, 0);
        }

        private void LockInternal(GuardLockSource source, PawTriggerReason reason, string triggerNote, int triggerVk)
        {
            if (_isLocked)
            {
                return;
            }

            _isLocked = true;
            _lockSource = source;
            _lastTriggerNote = triggerNote ?? string.Empty;
            _lockReasonCategory = FormatLockReasonCategory(source, reason);
            _lockedAt = DateTime.Now;
            string associationId = Guid.NewGuid().ToString("N");
            _engine.Reset();
            _passphraseMatcher.Reset();
            _lockedDownKeys.Clear();
            if (triggerVk > 0)
            {
                _lockedDownKeys.Add(triggerVk);
            }
            UpdateAutoUnlockDeadline();

            if (source == GuardLockSource.AutoCatPaw)
            {
                _settings.IncrementBlockedCount(DateTime.Today);
                NotifyTodayCountChangedAsync();
            }

            LogLock(associationId);
            KickOffPhotoCapture(associationId);

            EmitStateChanged();
        }

        public void Unlock(UnlockMethod method, string reasonNote)
        {
            if (!_isLocked)
            {
                return;
            }

            _isLocked = false;
            _lockSource = GuardLockSource.None;
            _lastTriggerNote = reasonNote ?? string.Empty;
            _autoUnlockAt = null;
            _engine.Reset();
            _passphraseMatcher.Reset();
            _lockedDownKeys.Clear();
            ResetModifierFlags();

            LogUnlock(method);

            EmitStateChanged();
        }

        public GuardStateSnapshot GetSnapshot()
        {
            GuardStateSnapshot snap = new GuardStateSnapshot();
            snap.IsLocked = _isLocked;
            snap.IsPaused = _isPaused;
            snap.AutoDetectEnabled = _settings.AutoDetectEnabled;
            snap.LockSource = _lockSource;
            snap.LastTriggerNote = _lastTriggerNote;
            snap.PassphraseMatchedLength = _passphraseMatcher.MatchedPrefixLength;
            snap.PassphraseTargetLength = _passphraseMatcher.TargetLength;
            snap.TodayBlockedCount = _settings.TodayBlockedCount;
            snap.AutoUnlockAt = _autoUnlockAt;
            return snap;
        }

        public void EmergencyRelease()
        {
            _isLocked = false;
            _autoUnlockAt = null;
            UnhookAll();
        }

        private void UpdateAutoUnlockDeadline()
        {
            if (_settings.AutoUnlockMinutes > 0)
            {
                _autoUnlockAt = DateTime.Now.AddMinutes(_settings.AutoUnlockMinutes);
            }
            else
            {
                _autoUnlockAt = null;
            }
        }

        private void OnMaintenanceTick(object sender, EventArgs e)
        {
            if (!_isLocked)
            {
                if (!_suppressHotkeysForRecording)
                {
                    DetectionDecision decision = _engine.CheckHold((long)NativeMethods.GetTickCount64());
                    if (decision.Triggered)
                        Lock(GuardLockSource.AutoCatPaw, decision.Reason, decision.Summary, decision.TriggerVk);
                }
                return;
            }

            if (_autoUnlockAt.HasValue && DateTime.Now >= _autoUnlockAt.Value)
            {
                Unlock(UnlockMethod.AutoTimeout, "已达到定时自动解锁时间");
                return;
            }

            long nowMs = (long)NativeMethods.GetTickCount64();
            if (_passphraseMatcher.CheckTimeout(nowMs, 4500))
            {
                NotifyPassphraseProgressAsync(0, _passphraseMatcher.TargetLength);
            }
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool isKeyDown = (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN);
                bool isKeyUp = (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP);

                if (isKeyDown || isKeyUp)
                {
                    NativeMethods.KBDLLHOOKSTRUCT kb =
                        (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                    int vk = (int)kb.vkCode;
                    long nowMs = (long)NativeMethods.GetTickCount64();

                    UpdateTrackedModifiers(vk, isKeyDown);

                    if (_isLocked)
                    {
                        return HandleLockedKeyEvent(vk, isKeyDown, isKeyUp, nowMs, nCode, wParam, lParam);
                    }
                    else
                    {
                        bool swallow = HandleUnlockedKeyEvent(vk, isKeyDown, isKeyUp, nowMs);
                        if (swallow)
                        {
                            return (IntPtr)1;
                        }
                    }
                }
            }

            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private IntPtr HandleLockedKeyEvent(int vk, bool isKeyDown, bool isKeyUp, long nowMs, int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (isKeyUp)
            {
                _lockedDownKeys.Remove(vk);
                // Allow modifier KEYUP through so OS modifier state never gets stuck after hotkey lock/unlock
                if (KeyboardLayout.IsModifierKey(vk))
                {
                    return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
                }
                return (IntPtr)1;
            }

            // KeyDown while locked
            bool ctrl = IsCtrlDown();
            bool alt = IsAltDown();
            bool shift = IsShiftDown();
            bool win = IsWinDown();

            if (!KeyboardLayout.IsModifierKey(vk))
            {
                // Ignore held-key auto-repeat while locked (prevents lock-key hold from triggering unlock)
                if (!_lockedDownKeys.Contains(vk))
                {
                    _lockedDownKeys.Add(vk);

                    if (_unlockHotkey != null && _unlockHotkey.Matches(vk, ctrl, alt, shift, win))
                    {
                        Unlock(UnlockMethod.GlobalHotkey, "快捷键已解锁");
                        return (IntPtr)1;
                    }

                    char ch;
                    if (!ctrl && !alt && !win && KeyboardLayout.TryGetPassphraseChar(vk, out ch))
                    {
                        bool unlocked = _passphraseMatcher.FeedChar(ch, nowMs);
                        int matched = _passphraseMatcher.MatchedPrefixLength;
                        int target = _passphraseMatcher.TargetLength;
                        NotifyPassphraseProgressAsync(matched, target);

                        if (unlocked)
                        {
                            Unlock(UnlockMethod.Passphrase, "口令已解锁");
                        }
                    }
                }
            }

            // Consume all keydowns while locked so nothing leaks to the foreground app
            return (IntPtr)1;
        }

        private bool HandleUnlockedKeyEvent(int vk, bool isKeyDown, bool isKeyUp, long nowMs)
        {
            if (isKeyUp)
            {
                _engine.OnKeyUp(vk, nowMs);
                return false;
            }

            // Check manual lock hotkey (unless user is actively recording a hotkey in UI)
            if (!_suppressHotkeysForRecording && !KeyboardLayout.IsModifierKey(vk))
            {
                bool ctrl = IsCtrlDown();
                bool alt = IsAltDown();
                bool shift = IsShiftDown();
                bool win = IsWinDown();

                if (_lockHotkey != null && _lockHotkey.Matches(vk, ctrl, alt, shift, win))
                {
                    Lock(GuardLockSource.ManualHotkey, "已通过快捷键手动锁住", vk);
                    return true;
                }
            }

            // Auto cat paw + hold-key detection (shared trigger path & counter)
            if (!_suppressHotkeysForRecording)
            {
                DetectionDecision decision = _engine.OnKeyDown(vk, nowMs);
                if (decision.Triggered)
                {
                    Lock(GuardLockSource.AutoCatPaw, decision.Reason, decision.Summary, decision.TriggerVk);
                    return true;
                }
            }

            return false;
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _isLocked)
            {
                if (_pointerTracker.ShouldBlockPointerEvent(_settings.LockTouchpad, _settings.LockMouse))
                {
                    return (IntPtr)1;
                }
            }

            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void UpdateTrackedModifiers(int vk, bool isDown)
        {
            switch (vk)
            {
                case KeyboardLayout.VK_LCONTROL: _ctrlLeftDown = isDown; break;
                case KeyboardLayout.VK_RCONTROL: _ctrlRightDown = isDown; break;
                case KeyboardLayout.VK_CONTROL: _ctrlLeftDown = isDown; _ctrlRightDown = isDown; break;
                case KeyboardLayout.VK_LMENU: _altLeftDown = isDown; break;
                case KeyboardLayout.VK_RMENU: _altRightDown = isDown; break;
                case KeyboardLayout.VK_MENU: _altLeftDown = isDown; _altRightDown = isDown; break;
                case KeyboardLayout.VK_LSHIFT: _shiftLeftDown = isDown; break;
                case KeyboardLayout.VK_RSHIFT: _shiftRightDown = isDown; break;
                case KeyboardLayout.VK_SHIFT: _shiftLeftDown = isDown; _shiftRightDown = isDown; break;
                case KeyboardLayout.VK_LWIN: _winLeftDown = isDown; break;
                case KeyboardLayout.VK_RWIN: _winRightDown = isDown; break;
            }
        }

        private void ResetModifierFlags()
        {
            _ctrlLeftDown = false;
            _ctrlRightDown = false;
            _altLeftDown = false;
            _altRightDown = false;
            _shiftLeftDown = false;
            _shiftRightDown = false;
            _winLeftDown = false;
            _winRightDown = false;
        }

        private bool IsCtrlDown()
        {
            return _ctrlLeftDown || _ctrlRightDown || (NativeMethods.GetAsyncKeyState(KeyboardLayout.VK_CONTROL) & 0x8000) != 0;
        }

        private bool IsAltDown()
        {
            return _altLeftDown || _altRightDown || (NativeMethods.GetAsyncKeyState(KeyboardLayout.VK_MENU) & 0x8000) != 0;
        }

        private bool IsShiftDown()
        {
            return _shiftLeftDown || _shiftRightDown || (NativeMethods.GetAsyncKeyState(KeyboardLayout.VK_SHIFT) & 0x8000) != 0;
        }

        private bool IsWinDown()
        {
            return _winLeftDown || _winRightDown
                || (NativeMethods.GetAsyncKeyState(KeyboardLayout.VK_LWIN) & 0x8000) != 0
                || (NativeMethods.GetAsyncKeyState(KeyboardLayout.VK_RWIN) & 0x8000) != 0;
        }

        private static IntPtr GetCurrentModuleHandle()
        {
            try
            {
                using (Process curProcess = Process.GetCurrentProcess())
                using (ProcessModule curModule = curProcess.MainModule)
                {
                    return NativeMethods.GetModuleHandle(curModule != null ? curModule.ModuleName : null);
                }
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        private void OnPointerTrackerStatusChanged(PointerDeviceSummary summary)
        {
            Action<PointerDeviceSummary> handler = PointerStatusChanged;
            if (handler == null) return;
            _dispatcher.BeginInvoke(new Action(delegate { handler(summary); }));
        }

        private void EmitStateChanged()
        {
            Action<GuardStateSnapshot> handler = StateChanged;
            if (handler == null) return;
            GuardStateSnapshot snap = GetSnapshot();
            _dispatcher.BeginInvoke(new Action(delegate { handler(snap); }));
        }

        private void NotifyPassphraseProgressAsync(int matched, int target)
        {
            Action<int, int> handler = PassphraseProgressChanged;
            if (handler == null) return;
            _dispatcher.BeginInvoke(new Action(delegate { handler(matched, target); }));
        }

        private void NotifyTodayCountChangedAsync()
        {
            Action handler = TodayCountChanged;
            if (handler == null) return;
            _dispatcher.BeginInvoke(new Action(delegate { handler(); }));
        }

        private void LogLock(string associationId)
        {
            if (_logger == null) return;
            _logger.WriteLock(LogFormat.Lock(_lockReasonCategory, _lastTriggerNote + "; 关联ID=" + associationId));
        }

        private void LogUnlock(UnlockMethod method)
        {
            if (_logger == null) return;
            double seconds = _lockedAt.HasValue ? (DateTime.Now - _lockedAt.Value).TotalSeconds : 0.0;
            _logger.WriteUnlock(LogFormat.Unlock(
                FormatUnlockMethod(method),
                string.IsNullOrEmpty(_lockReasonCategory) ? "未知" : _lockReasonCategory,
                seconds));
        }

        private void KickOffPhotoCapture(string associationId)
        {
            if (_photoService == null || !_settings.PhotoOnLock)
            {
                return;
            }

            // Background thread: never blocks the lock animation / UI, and the capture
            // enforces its own ~3 s timeout before releasing the camera.
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                _photoService.TryCaptureLockPhoto(associationId);
            });
        }

        private static string FormatLockReasonCategory(GuardLockSource source, PawTriggerReason reason)
        {
            switch (source)
            {
                case GuardLockSource.AutoCatPaw:
                    return reason == PawTriggerReason.HoldTimeout
                        ? "自动检测-按住超时"
                        : "自动检测-多键并发";
                case GuardLockSource.ManualHotkey:
                    return "手动锁定（全局快捷键）";
                case GuardLockSource.ManualButtonOrTray:
                    return "手动锁定（按钮/托盘）";
                default:
                    return "手动锁定";
            }
        }

        private static string FormatUnlockMethod(UnlockMethod method)
        {
            switch (method)
            {
                case UnlockMethod.GlobalHotkey: return "全局快捷键";
                case UnlockMethod.Passphrase: return "短口令";
                case UnlockMethod.AutoTimeout: return "超时自动解锁";
                case UnlockMethod.TrayMenu: return "托盘菜单";
                case UnlockMethod.Capsule: return "胶囊按钮";
                case UnlockMethod.MainButton: return "主界面按钮";
                default: return "未知";
            }
        }

        private void UnhookAll()
        {
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _maintenanceTimer.Stop();
            EmergencyRelease();
            _pointerTracker.Dispose();
        }
    }
}
