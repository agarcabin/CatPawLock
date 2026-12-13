using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CatPawLock.Native
{
    public enum PointerDeviceKind
    {
        Unknown = 0,
        Touchpad = 1,
        ExternalMouse = 2
    }

    public sealed class PointerDeviceSummary
    {
        public bool HasTouchpad { get; set; }
        public bool HasExternalMouse { get; set; }
        public int TouchpadDeviceCount { get; set; }
        public int MouseDeviceCount { get; set; }
        public PointerDeviceKind LastActiveKind { get; set; }
        public string StatusText { get; set; }
    }

    public sealed class PointerDeviceTracker : IDisposable
    {
        private static readonly string[] TouchpadKeywords = new string[]
        {
            "SYN", "SYNAPTICS", "ELAN", "ETD", "ALPS", "TOUCHPAD", "TRACKPAD",
            "MSFT0001", "VID_06CB", "VID_04F3", "GDX", "GOODIX", "CIRQUE", "FOCALTECH", "ATML"
        };

        private readonly Dictionary<IntPtr, PointerDeviceKind> _deviceKinds = new Dictionary<IntPtr, PointerDeviceKind>();
        private readonly HashSet<string> _ptpHardwarePrefixes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private HwndSource _messageWindow;
        private bool _disposed;

        private bool _hasTouchpad;
        private bool _hasExternalMouse;
        private int _touchpadCount;
        private int _mouseCount;

        private PointerDeviceKind _lastActiveKind;
        private long _lastTouchpadTickMs;
        private long _lastTouchpadHidTickMs;
        private long _lastMouseTickMs;

        public event Action<PointerDeviceSummary> StatusChanged;

        public bool HasTouchpad
        {
            get { return _hasTouchpad; }
        }

        public bool HasExternalMouse
        {
            get { return _hasExternalMouse; }
        }

        public PointerDeviceKind LastActiveKind
        {
            get { return _lastActiveKind; }
        }

        public void Start(bool registerWindowListener)
        {
            RefreshDeviceCatalog();

            if (!registerWindowListener)
            {
                return;
            }

            if (_messageWindow != null)
            {
                return;
            }

            HwndSourceParameters parameters = new HwndSourceParameters("CatPawLock_RawInputSink");
            parameters.Width = 0;
            parameters.Height = 0;
            parameters.PositionX = 0;
            parameters.PositionY = 0;
            parameters.WindowStyle = 0;
            parameters.ParentWindow = new IntPtr(-3); // HWND_MESSAGE

            _messageWindow = new HwndSource(parameters);
            _messageWindow.AddHook(WndProc);

            NativeMethods.RAWINPUTDEVICE[] devices = new NativeMethods.RAWINPUTDEVICE[2];

            // Generic Desktop Mouse
            devices[0].usUsagePage = NativeMethods.HID_USAGE_PAGE_GENERIC;
            devices[0].usUsage = NativeMethods.HID_USAGE_GENERIC_MOUSE;
            devices[0].dwFlags = NativeMethods.RIDEV_INPUTSINK | NativeMethods.RIDEV_DEVNOTIFY;
            devices[0].hwndTarget = _messageWindow.Handle;

            // HID Precision Touchpad (Digitizer / Touch Pad)
            devices[1].usUsagePage = NativeMethods.HID_USAGE_PAGE_DIGITIZER;
            devices[1].usUsage = NativeMethods.HID_USAGE_DIGITIZER_TOUCHPAD;
            devices[1].dwFlags = NativeMethods.RIDEV_INPUTSINK | NativeMethods.RIDEV_DEVNOTIFY;
            devices[1].hwndTarget = _messageWindow.Handle;

            NativeMethods.RegisterRawInputDevices(
                devices,
                (uint)devices.Length,
                (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICE)));
        }

        public void RefreshDeviceCatalog()
        {
            _deviceKinds.Clear();
            _ptpHardwarePrefixes.Clear();
            _hasTouchpad = false;
            _hasExternalMouse = false;
            _touchpadCount = 0;
            _mouseCount = 0;

            uint numDevices = 0;
            uint listItemSize = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTDEVICELIST));
            if (NativeMethods.GetRawInputDeviceList(IntPtr.Zero, ref numDevices, listItemSize) != 0 || numDevices == 0)
            {
                NotifyStatusChanged();
                return;
            }

            IntPtr buffer = Marshal.AllocHGlobal((int)(numDevices * listItemSize));
            try
            {
                uint fetched = NativeMethods.GetRawInputDeviceList(buffer, ref numDevices, listItemSize);
                if (fetched == uint.MaxValue)
                {
                    NotifyStatusChanged();
                    return;
                }

                List<NativeMethods.RAWINPUTDEVICELIST> rawList = new List<NativeMethods.RAWINPUTDEVICELIST>((int)fetched);
                for (int i = 0; i < (int)fetched; i++)
                {
                    IntPtr itemPtr = new IntPtr(buffer.ToInt64() + i * listItemSize);
                    NativeMethods.RAWINPUTDEVICELIST item =
                        (NativeMethods.RAWINPUTDEVICELIST)Marshal.PtrToStructure(itemPtr, typeof(NativeMethods.RAWINPUTDEVICELIST));
                    rawList.Add(item);
                }

                // Pass 1: discover HID Precision Touchpad devices and record their hardware prefix
                for (int i = 0; i < rawList.Count; i++)
                {
                    if (rawList[i].dwType != NativeMethods.RIM_TYPEHID)
                    {
                        continue;
                    }

                    NativeMethods.RID_DEVICE_INFO info;
                    if (TryGetDeviceInfo(rawList[i].hDevice, out info)
                        && info.hid.usUsagePage == NativeMethods.HID_USAGE_PAGE_DIGITIZER
                        && info.hid.usUsage == NativeMethods.HID_USAGE_DIGITIZER_TOUCHPAD)
                    {
                        _deviceKinds[rawList[i].hDevice] = PointerDeviceKind.Touchpad;
                        _hasTouchpad = true;
                        _touchpadCount++;

                        string name = GetDeviceName(rawList[i].hDevice);
                        string prefix = ExtractHardwarePrefix(name);
                        if (!string.IsNullOrEmpty(prefix))
                        {
                            _ptpHardwarePrefixes.Add(prefix);
                        }
                    }
                }

                // Pass 2: classify RIM_TYPEMOUSE devices as Touchpad vs ExternalMouse
                for (int i = 0; i < rawList.Count; i++)
                {
                    if (rawList[i].dwType != NativeMethods.RIM_TYPEMOUSE)
                    {
                        continue;
                    }

                    string name = GetDeviceName(rawList[i].hDevice);
                    if (IsTouchpadDeviceName(name))
                    {
                        _deviceKinds[rawList[i].hDevice] = PointerDeviceKind.Touchpad;
                        _hasTouchpad = true;
                        _touchpadCount++;
                    }
                    else
                    {
                        _deviceKinds[rawList[i].hDevice] = PointerDeviceKind.ExternalMouse;
                        _hasExternalMouse = true;
                        _mouseCount++;
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            NotifyStatusChanged();
        }

        public PointerDeviceSummary GetSummary()
        {
            PointerDeviceSummary summary = new PointerDeviceSummary();
            summary.HasTouchpad = _hasTouchpad;
            summary.HasExternalMouse = _hasExternalMouse;
            summary.TouchpadDeviceCount = _touchpadCount;
            summary.MouseDeviceCount = _mouseCount;
            summary.LastActiveKind = _lastActiveKind;
            summary.StatusText = BuildStatusText();
            return summary;
        }

        private string BuildStatusText()
        {
            string detected;
            if (_hasTouchpad && _hasExternalMouse)
            {
                detected = "已识别触控板与外接鼠标";
            }
            else if (_hasTouchpad)
            {
                detected = "已识别笔记本触控板";
            }
            else if (_hasExternalMouse)
            {
                detected = "已识别外接鼠标（本机未检测到触控板）";
            }
            else
            {
                detected = "未检测到独立指针设备";
            }

            if (_lastActiveKind == PointerDeviceKind.Touchpad)
            {
                return detected + " · 最近操作：触控板";
            }
            if (_lastActiveKind == PointerDeviceKind.ExternalMouse)
            {
                return detected + " · 最近操作：鼠标";
            }
            return detected;
        }

        public bool ShouldBlockPointerEvent(bool lockTouchpad, bool lockMouse)
        {
            if (lockTouchpad && lockMouse)
            {
                return true;
            }
            if (!lockTouchpad && !lockMouse)
            {
                return false;
            }

            long now = (long)NativeMethods.GetTickCount64();
            const long ActiveWindowMs = 200;

            if (lockTouchpad && !lockMouse)
            {
                // Desktop or machine without touchpad: never accidentally lock the user's mouse
                if (!_hasTouchpad)
                {
                    return false;
                }

                bool touchpadRecent = _lastTouchpadTickMs > 0 && (now - _lastTouchpadTickMs) <= ActiveWindowMs;
                bool mouseMoreRecent = _lastMouseTickMs > _lastTouchpadTickMs && (now - _lastMouseTickMs) <= ActiveWindowMs;

                if (touchpadRecent && !mouseMoreRecent)
                {
                    return true;
                }
                return _lastActiveKind == PointerDeviceKind.Touchpad && !mouseMoreRecent;
            }

            // !lockTouchpad && lockMouse
            if (!_hasExternalMouse && _hasTouchpad)
            {
                return false;
            }

            bool mouseRecent = _lastMouseTickMs > 0 && (now - _lastMouseTickMs) <= ActiveWindowMs;
            bool touchpadMoreRecent = _lastTouchpadTickMs > _lastMouseTickMs && (now - _lastTouchpadTickMs) <= ActiveWindowMs;

            if (mouseRecent && !touchpadMoreRecent)
            {
                return true;
            }
            return _lastActiveKind == PointerDeviceKind.ExternalMouse && !touchpadMoreRecent;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeMethods.WM_INPUT)
            {
                HandleRawInput(lParam);
            }
            else if (msg == NativeMethods.WM_INPUT_DEVICE_CHANGE)
            {
                RefreshDeviceCatalog();
            }
            return IntPtr.Zero;
        }

        private void HandleRawInput(IntPtr hRawInput)
        {
            uint headerSize = (uint)Marshal.SizeOf(typeof(NativeMethods.RAWINPUTHEADER));
            uint size = headerSize;
            IntPtr headerPtr = Marshal.AllocHGlobal((int)headerSize);
            try
            {
                uint result = NativeMethods.GetRawInputData(
                    hRawInput,
                    NativeMethods.RID_INPUT,
                    headerPtr,
                    ref size,
                    headerSize);

                if (result == uint.MaxValue)
                {
                    // Re-query required size when full input doesn't fit in header-only buffer
                    uint needed = 0;
                    NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, IntPtr.Zero, ref needed, headerSize);
                    if (needed == 0 || needed > 4096)
                    {
                        return;
                    }
                    IntPtr fullBuf = Marshal.AllocHGlobal((int)needed);
                    try
                    {
                        if (NativeMethods.GetRawInputData(hRawInput, NativeMethods.RID_INPUT, fullBuf, ref needed, headerSize) == uint.MaxValue)
                        {
                            return;
                        }
                        NativeMethods.RAWINPUTHEADER fullHeader =
                            (NativeMethods.RAWINPUTHEADER)Marshal.PtrToStructure(fullBuf, typeof(NativeMethods.RAWINPUTHEADER));
                        ProcessRawInputHeader(fullHeader);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(fullBuf);
                    }
                    return;
                }

                NativeMethods.RAWINPUTHEADER header =
                    (NativeMethods.RAWINPUTHEADER)Marshal.PtrToStructure(headerPtr, typeof(NativeMethods.RAWINPUTHEADER));
                ProcessRawInputHeader(header);
            }
            finally
            {
                Marshal.FreeHGlobal(headerPtr);
            }
        }

        private void ProcessRawInputHeader(NativeMethods.RAWINPUTHEADER header)
        {
            long now = (long)NativeMethods.GetTickCount64();
            PointerDeviceKind previous = _lastActiveKind;

            if (header.dwType == NativeMethods.RIM_TYPEHID)
            {
                PointerDeviceKind kind;
                if (!_deviceKinds.TryGetValue(header.hDevice, out kind))
                {
                    NativeMethods.RID_DEVICE_INFO info;
                    if (TryGetDeviceInfo(header.hDevice, out info)
                        && info.hid.usUsagePage == NativeMethods.HID_USAGE_PAGE_DIGITIZER
                        && info.hid.usUsage == NativeMethods.HID_USAGE_DIGITIZER_TOUCHPAD)
                    {
                        kind = PointerDeviceKind.Touchpad;
                        _deviceKinds[header.hDevice] = kind;
                        _hasTouchpad = true;
                    }
                }

                if (kind == PointerDeviceKind.Touchpad)
                {
                    _lastTouchpadHidTickMs = now;
                    _lastTouchpadTickMs = now;
                    _lastActiveKind = PointerDeviceKind.Touchpad;
                }
            }
            else if (header.dwType == NativeMethods.RIM_TYPEMOUSE)
            {
                if (header.hDevice == IntPtr.Zero)
                {
                    // Windows Precision Touchpad synthesizes mouse messages with hDevice == NULL
                    if (_lastTouchpadHidTickMs > 0 && (now - _lastTouchpadHidTickMs) <= 220)
                    {
                        _lastTouchpadTickMs = now;
                        _lastActiveKind = PointerDeviceKind.Touchpad;
                    }
                }
                else
                {
                    PointerDeviceKind kind;
                    if (!_deviceKinds.TryGetValue(header.hDevice, out kind))
                    {
                        string name = GetDeviceName(header.hDevice);
                        kind = IsTouchpadDeviceName(name) ? PointerDeviceKind.Touchpad : PointerDeviceKind.ExternalMouse;
                        _deviceKinds[header.hDevice] = kind;
                        if (kind == PointerDeviceKind.Touchpad)
                        {
                            _hasTouchpad = true;
                        }
                        else
                        {
                            _hasExternalMouse = true;
                        }
                    }

                    if (kind == PointerDeviceKind.Touchpad)
                    {
                        _lastTouchpadTickMs = now;
                        _lastActiveKind = PointerDeviceKind.Touchpad;
                    }
                    else
                    {
                        _lastMouseTickMs = now;
                        _lastActiveKind = PointerDeviceKind.ExternalMouse;
                    }
                }
            }

            if (_lastActiveKind != previous)
            {
                NotifyStatusChanged();
            }
        }

        private bool IsTouchpadDeviceName(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return false;
            }

            string prefix = ExtractHardwarePrefix(deviceName);
            if (!string.IsNullOrEmpty(prefix) && _ptpHardwarePrefixes.Contains(prefix))
            {
                return true;
            }

            string upper = deviceName.ToUpperInvariant();
            for (int i = 0; i < TouchpadKeywords.Length; i++)
            {
                if (upper.IndexOf(TouchpadKeywords[i], StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static string ExtractHardwarePrefix(string deviceName)
        {
            if (string.IsNullOrWhiteSpace(deviceName))
            {
                return string.Empty;
            }

            // Typical format: \\?\HID#VEN_ELAN&DEV_1200&Col02#...
            int firstHash = deviceName.IndexOf('#');
            if (firstHash < 0)
            {
                return string.Empty;
            }
            int secondHash = deviceName.IndexOf('#', firstHash + 1);
            if (secondHash < 0)
            {
                return string.Empty;
            }

            string hwSegment = deviceName.Substring(firstHash + 1, secondHash - firstHash - 1);
            int colIdx = hwSegment.IndexOf("&Col", StringComparison.OrdinalIgnoreCase);
            if (colIdx > 0)
            {
                hwSegment = hwSegment.Substring(0, colIdx);
            }
            return hwSegment;
        }

        private static string GetDeviceName(IntPtr hDevice)
        {
            uint charCount = 0;
            NativeMethods.GetRawInputDeviceInfo(hDevice, NativeMethods.RIDI_DEVICENAME, IntPtr.Zero, ref charCount);
            if (charCount == 0 || charCount > 1024)
            {
                return string.Empty;
            }

            IntPtr buf = Marshal.AllocHGlobal((int)(charCount * 2));
            try
            {
                uint res = NativeMethods.GetRawInputDeviceInfo(hDevice, NativeMethods.RIDI_DEVICENAME, buf, ref charCount);
                if (res == uint.MaxValue)
                {
                    return string.Empty;
                }
                return Marshal.PtrToStringUni(buf) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private static bool TryGetDeviceInfo(IntPtr hDevice, out NativeMethods.RID_DEVICE_INFO info)
        {
            info = new NativeMethods.RID_DEVICE_INFO();
            uint size = (uint)Marshal.SizeOf(typeof(NativeMethods.RID_DEVICE_INFO));
            info.cbSize = size;

            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                Marshal.StructureToPtr(info, buf, false);
                uint res = NativeMethods.GetRawInputDeviceInfo(hDevice, NativeMethods.RIDI_DEVICEINFO, buf, ref size);
                if (res == uint.MaxValue)
                {
                    return false;
                }
                info = (NativeMethods.RID_DEVICE_INFO)Marshal.PtrToStructure(buf, typeof(NativeMethods.RID_DEVICE_INFO));
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
        }

        private void NotifyStatusChanged()
        {
            Action<PointerDeviceSummary> handler = StatusChanged;
            if (handler != null)
            {
                handler(GetSummary());
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (_messageWindow != null)
            {
                _messageWindow.RemoveHook(WndProc);
                _messageWindow.Dispose();
                _messageWindow = null;
            }
        }
    }
}
