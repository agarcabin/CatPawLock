using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CatPawLock.Core;
using CatPawLock.Native;
using CatPawLock.UI;

namespace CatPawLock
{
    public sealed class CatPawApp : Application
    {
        private const string SingleInstanceMutexName = @"Local\CatPawLock_SingleInstance_v1";
        private static readonly uint WakeMessageId = NativeMethods.RegisterWindowMessage("CatPawLock_ShowMainWindow_v1");

        private Mutex _instanceMutex;
        private AppSettings _settings;
        private LogService _logger;
        private PhotoService _photoService;
        private InputGuardService _guard;
        private MainWindow _mainWindow;
        private LockOverlayWindow _overlayWindow;
        private TrayIconManager _tray;

        [STAThread]
        public static int Main(string[] args)
        {
            string photoTestPath = ParsePhotoTestArg(args);
            if (!string.IsNullOrEmpty(photoTestPath))
            {
                return RunPhotoTest(photoTestPath);
            }

            string screenshotDir = ParseScreenshotDemoArg(args);
            if (!string.IsNullOrEmpty(screenshotDir))
            {
                return RunScreenshotDemo(screenshotDir);
            }

            bool startMinimized = HasArg(args, "--minimized");

            bool createdNew;
            Mutex mutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            if (!createdNew)
            {
                NativeMethods.PostMessage(new IntPtr(NativeMethods.HWND_BROADCAST), WakeMessageId, IntPtr.Zero, IntPtr.Zero);
                mutex.Dispose();
                return 0;
            }

            CatPawApp app = new CatPawApp();
            app._instanceMutex = mutex;
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            AppDomain.CurrentDomain.UnhandledException += delegate { app.EmergencyCleanup(); };
            AppDomain.CurrentDomain.ProcessExit += delegate { app.EmergencyCleanup(); };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                app.EmergencyCleanup();
                e.Handled = false;
            };
            app.SessionEnding += delegate { app.EmergencyCleanup(); };
            app.Exit += delegate { app.CleanupResources(); };

            app.Startup += delegate
            {
                app.InitializeLiveSession(startMinimized);
            };

            return app.Run();
        }

        private void InitializeLiveSession(bool startMinimized)
        {
            _settings = AppSettings.Load(AppSettings.DefaultSettingsPath, DateTime.Today);
            _settings.LaunchAtStartup = StartupManager.IsEnabled();

            _logger = LogService.CreateDefault();
            _logger.WriteStartup(string.Format("程序启动 v{0}（配置={1}）", AppInfo.Version, AppSettings.DefaultSettingsPath));

            _photoService = new PhotoService(new DirectShowCameraCapture(), PhotoService.DefaultDirectory, _logger);

            _guard = new InputGuardService(Dispatcher, _settings, _logger, _photoService);
            _mainWindow = new MainWindow(_settings, false, WakeMessageId);
            _overlayWindow = new LockOverlayWindow();
            _tray = new TrayIconManager();

            WireEvents();

            _guard.Start(true);
            _mainWindow.SyncSettingsToUi();
            _mainWindow.UpdateGuardState(_guard.GetSnapshot());
            _mainWindow.UpdatePointerStatus(_guard.GetPointerSummary());
            _tray.UpdateState(_guard.GetSnapshot(), _settings);

            if (!startMinimized)
            {
                _mainWindow.ShowAndActivate();
            }
        }

        private void WireEvents()
        {
            _mainWindow.LockOrUnlockRequested += delegate
            {
                ToggleLockState(UnlockMethod.MainButton);
            };
            _mainWindow.TogglePauseRequested += TogglePauseState;
            _mainWindow.ClearPhotosRequested += ClearPhotos;
            _mainWindow.HotkeyRecordingChanged += delegate(bool recording)
            {
                _guard.SuppressHotkeysForRecording = recording;
            };
            _mainWindow.StartupToggleChanged += delegate(bool enabled)
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                bool ok = StartupManager.SetEnabled(enabled, exePath);
                if (!ok)
                {
                    _settings.LaunchAtStartup = StartupManager.IsEnabled();
                    _mainWindow.SyncSettingsToUi();
                }
            };
            _mainWindow.SettingsModified += SaveAndApplySettings;

            _overlayWindow.UnlockRequested += delegate
            {
                _guard.Unlock(UnlockMethod.Capsule, "点击胶囊已解锁");
            };

            _tray.OpenMainRequested += delegate
            {
                _mainWindow.ShowAndActivate();
            };
            _tray.LockOrUnlockRequested += delegate
            {
                ToggleLockState(UnlockMethod.TrayMenu);
            };
            _tray.ToggleAutoDetectRequested += delegate
            {
                _settings.AutoDetectEnabled = !_settings.AutoDetectEnabled;
                _mainWindow.SyncSettingsToUi();
                SaveAndApplySettings();
            };
            _tray.TogglePauseRequested += TogglePauseState;
            _tray.ToggleLockTouchpadRequested += delegate
            {
                _settings.LockTouchpad = !_settings.LockTouchpad;
                _mainWindow.SyncSettingsToUi();
                SaveAndApplySettings();
            };
            _tray.ToggleLockMouseRequested += delegate
            {
                _settings.LockMouse = !_settings.LockMouse;
                _mainWindow.SyncSettingsToUi();
                SaveAndApplySettings();
            };
            _tray.ExitRequested += delegate
            {
                ExitApplication();
            };

            _guard.StateChanged += OnGuardStateChanged;
            _guard.PassphraseProgressChanged += delegate(int matched, int target)
            {
                if (_overlayWindow != null && _overlayWindow.IsVisible)
                {
                    _overlayWindow.UpdateProgressDots(matched, target);
                }
            };
            _guard.PointerStatusChanged += delegate(PointerDeviceSummary summary)
            {
                _mainWindow.UpdatePointerStatus(summary);
            };
            _guard.TodayCountChanged += delegate
            {
                _settings.Save(AppSettings.DefaultSettingsPath);
            };
        }

        private void ToggleLockState(UnlockMethod unlockMethod)
        {
            if (_guard.IsLocked)
            {
                _guard.Unlock(unlockMethod, "手动已解锁");
            }
            else
            {
                _guard.Lock(GuardLockSource.ManualButtonOrTray, "已手动锁住键盘");
            }
        }

        private void ClearPhotos()
        {
            if (_photoService == null)
            {
                return;
            }
            int removed = _photoService.ClearAll();
            if (_logger != null)
            {
                _logger.WriteInfo(string.Format("已清空证据照片目录（删除 {0} 张）", removed));
            }
        }

        private void TogglePauseState()
        {
            _guard.SetPaused(!_guard.IsPaused);
        }

        private void SaveAndApplySettings()
        {
            _settings.Normalize(DateTime.Today);
            _settings.Save(AppSettings.DefaultSettingsPath);
            _guard.ApplySettings(_settings);
            _tray.UpdateState(_guard.GetSnapshot(), _settings);
            UpdateOverlayVisibility(_guard.GetSnapshot());
        }

        private void OnGuardStateChanged(GuardStateSnapshot snapshot)
        {
            _mainWindow.UpdateGuardState(snapshot);
            _tray.UpdateState(snapshot, _settings);
            UpdateOverlayVisibility(snapshot);
        }

        private void UpdateOverlayVisibility(GuardStateSnapshot snapshot)
        {
            if (snapshot.IsLocked && _settings.ShowLockOverlay)
            {
                bool mouseFullyBlocked = _settings.LockMouse && _settings.LockTouchpad;
                _overlayWindow.UpdateDisplay(_settings, snapshot.PassphraseMatchedLength, snapshot.PassphraseTargetLength, mouseFullyBlocked);
                if (!_overlayWindow.IsVisible)
                {
                    _overlayWindow.Show();
                    _overlayWindow.PositionBottomRight();
                }
            }
            else if (_overlayWindow.IsVisible)
            {
                _overlayWindow.Hide();
            }
        }

        private void ExitApplication()
        {
            if (_mainWindow != null)
            {
                _mainWindow.AllowRealClose();
            }
            CleanupResources();
            Shutdown(0);
        }

        private void EmergencyCleanup()
        {
            if (_guard != null)
            {
                _guard.EmergencyRelease();
            }
        }

        private void CleanupResources()
        {
            if (_guard != null)
            {
                _guard.Dispose();
                _guard = null;
            }
            if (_tray != null)
            {
                _tray.Dispose();
                _tray = null;
            }
            if (_overlayWindow != null)
            {
                try { _overlayWindow.Close(); } catch { }
                _overlayWindow = null;
            }
            if (_mainWindow != null)
            {
                _mainWindow.AllowRealClose();
                try { _mainWindow.Close(); } catch { }
                _mainWindow = null;
            }
            if (_instanceMutex != null)
            {
                try { _instanceMutex.ReleaseMutex(); } catch { }
                _instanceMutex.Dispose();
                _instanceMutex = null;
            }
        }

        private static bool HasArg(string[] args, string flag)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string ParseScreenshotDemoArg(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--screenshot-demo", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static string ParsePhotoTestArg(string[] args)
        {
            if (args == null) return null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--photo-test", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        /// <summary>
        /// Scriptable camera diagnostic: tries to capture one JPEG to <paramref name="outputPath"/>
        /// and writes a stage-by-stage report to "&lt;outputPath&gt;.report.txt". Never registers
        /// hooks or opens a window. Exit 0 = captured, 2 = failed.
        /// </summary>
        private static int RunPhotoTest(string outputPath)
        {
            DirectShowCameraCapture capture = new DirectShowCameraCapture();
            capture.ReportPath = outputPath + ".report.txt";
            bool ok = capture.TryCapture(outputPath, 5000);

            string report = "result=" + (ok ? "success" : "fail") + Environment.NewLine
                + "path=" + outputPath + Environment.NewLine
                + "diagnostic=" + capture.LastError + Environment.NewLine;

            if (ok && File.Exists(outputPath))
            {
                try
                {
                    FileInfo fi = new FileInfo(outputPath);
                    report += "size=" + fi.Length + Environment.NewLine;
                }
                catch
                {
                }
            }

            try
            {
                File.WriteAllText(outputPath + ".report.txt", report, Encoding.UTF8);
            }
            catch
            {
            }

            return ok ? 0 : 2;
        }

        private static int RunScreenshotDemo(string outputDir)
        {
            Directory.CreateDirectory(outputDir);
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int exitCode = 0;

            app.Startup += delegate
            {
                try
                {
                    AppSettings demoSettings = new AppSettings();
                    demoSettings.TodayBlockedCount = 3;
                    demoSettings.LastBlockedDate = DateTime.Today.ToString("yyyy-MM-dd");

                    // Inspect real pointer devices on this host WITHOUT installing blocking hooks
                    PointerDeviceTracker probe = new PointerDeviceTracker();
                    probe.Start(false);
                    PointerDeviceSummary deviceSummary = probe.GetSummary();
                    probe.Dispose();

                    MainWindow mainWin = new MainWindow(demoSettings, true, 0);
                    mainWin.Left = -2000;
                    mainWin.Top = 60;
                    mainWin.ShowInTaskbar = false;
                    mainWin.SyncSettingsToUi();
                    mainWin.UpdatePointerStatus(deviceSummary);

                    GuardStateSnapshot monitoringSnap = new GuardStateSnapshot();
                    monitoringSnap.IsLocked = false;
                    monitoringSnap.IsPaused = false;
                    monitoringSnap.AutoDetectEnabled = true;
                    monitoringSnap.TodayBlockedCount = 3;
                    mainWin.UpdateGuardState(monitoringSnap);

                    mainWin.Show();
                    FlushDispatcher();

                    List<string> audit = mainWin.RunGeometryAudit();
                    SaveVisualPng(mainWin, Path.Combine(outputDir, "main-window.png"), 192.0, Color.FromRgb(0xF3, 0xEC, 0xE2));

                    // Locked state main window preview
                    GuardStateSnapshot lockedSnap = new GuardStateSnapshot();
                    lockedSnap.IsLocked = true;
                    lockedSnap.AutoDetectEnabled = true;
                    lockedSnap.TodayBlockedCount = 4;
                    mainWin.UpdateGuardState(lockedSnap);
                    FlushDispatcher();

                    SaveVisualPng(mainWin, Path.Combine(outputDir, "main-window-locked.png"), 192.0, Color.FromRgb(0xF3, 0xEC, 0xE2));

                    // Lock overlay capsule preview (showing 1 of 3 passphrase dots lit)
                    LockOverlayWindow overlay = new LockOverlayWindow();
                    overlay.Left = -2000;
                    overlay.Top = 60;
                    overlay.UpdateDisplay(demoSettings, 1, demoSettings.UnlockPassphrase.Length, false);
                    overlay.Show();
                    FlushDispatcher();

                    Rect btnRect = overlay.UnlockButtonLabel.TransformToAncestor(overlay.UnlockButtonElement)
                        .TransformBounds(new Rect(0, 0, overlay.UnlockButtonLabel.ActualWidth, overlay.UnlockButtonLabel.ActualHeight));
                    double btnCenterDelta = Math.Abs((btnRect.Left + btnRect.Width * 0.5) - overlay.UnlockButtonElement.ActualWidth * 0.5);
                    audit.Add(string.Format("OverlayCapsule={0:F1}x{1:F1}", overlay.CapsuleCard.ActualWidth, overlay.CapsuleCard.ActualHeight));
                    audit.Add(string.Format("CenterCheck[OverlayUnlockBtn]: delta={0:F2}px, pass={1}", btnCenterDelta, btnCenterDelta <= 1.2));
                    audit.Add(string.Format("HostPointerDetection: hasTouchpad={0}, hasMouse={1}, text={2}",
                        deviceSummary.HasTouchpad, deviceSummary.HasExternalMouse, deviceSummary.StatusText));

                    SaveVisualPng(overlay, Path.Combine(outputDir, "lock-overlay.png"), 192.0, Color.FromRgb(0xF3, 0xEC, 0xE2));

                    // Recent-log viewer preview (sample lines; no private data)
                    LogViewerWindow logViewer = new LogViewerWindow(null);
                    logViewer.Left = -2000;
                    logViewer.Top = 60;
                    logViewer.SetDemoLines(new string[]
                    {
                        "2026-12-13T09:12:01.204 [启动] 程序启动 v1.0.1（配置=C:\\Users\\...\\settings.json）",
                        "2026-12-13T09:14:33.981 [锁定] 锁定原因=自动检测-多键并发; 详情=检测到 3 个相邻按键同时被压下",
                        "2026-12-13T09:14:39.402 [解锁] 解锁方式=短口令; 锁定原因=自动检测-多键并发; 持续=5.4秒",
                        "2026-12-13T10:02:15.110 [锁定] 锁定原因=自动检测-按住超时; 详情=检测到按键持续按住超过 4 秒",
                        "2026-12-13T10:02:20.887 [解锁] 解锁方式=超时自动解锁; 锁定原因=自动检测-按住超时; 持续=5.8秒",
                        "2026-12-13T11:40:02.556 [拍照] 已保存证据照片 CatPawLock-20261213-114002-556.jpg"
                    });
                    logViewer.Show();
                    FlushDispatcher();
                    SaveVisualPng(logViewer, Path.Combine(outputDir, "log-viewer.png"), 192.0, Color.FromRgb(0xF3, 0xEC, 0xE2));
                    logViewer.Close();

                    overlay.Close();
                    mainWin.AllowRealClose();
                    mainWin.Close();

                    File.WriteAllLines(Path.Combine(outputDir, "layout-audit.txt"), audit.ToArray(), Encoding.UTF8);

                    for (int i = 0; i < audit.Count; i++)
                    {
                        if (audit[i].IndexOf("pass=False", StringComparison.OrdinalIgnoreCase) >= 0
                            || audit[i].IndexOf("overlap=True", StringComparison.OrdinalIgnoreCase) >= 0
                            || audit[i].IndexOf("clipped=True", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            exitCode = 2;
                        }
                    }
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.Combine(outputDir, "demo-error.txt"), ex.ToString(), Encoding.UTF8);
                    exitCode = 1;
                }
                finally
                {
                    app.Shutdown(exitCode);
                }
            };

            app.Run();
            return exitCode;
        }

        private static void FlushDispatcher()
        {
            DispatcherFrame frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(
                DispatcherPriority.Render,
                new DispatcherOperationCallback(delegate
                {
                    frame.Continue = false;
                    return null;
                }),
                null);
            Dispatcher.PushFrame(frame);
        }

        private static void SaveVisualPng(FrameworkElement element, string filePath, double dpi, Color backdropColor)
        {
            element.UpdateLayout();
            double width = element.ActualWidth;
            double height = element.ActualHeight;
            double scale = dpi / 96.0;
            int pxW = Math.Max(1, (int)Math.Ceiling(width * scale));
            int pxH = Math.Max(1, (int)Math.Ceiling(height * scale));

            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(backdropColor), null, new Rect(0, 0, width, height));
                VisualBrush vb = new VisualBrush(element);
                vb.Stretch = Stretch.None;
                dc.DrawRectangle(vb, null, new Rect(0, 0, width, height));
            }

            RenderTargetBitmap rtb = new RenderTargetBitmap(pxW, pxH, dpi, dpi, PixelFormats.Pbgra32);
            rtb.Render(dv);

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(filePath))
            {
                encoder.Save(fs);
            }
        }
    }
}
