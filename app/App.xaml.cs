using System;
using System.Threading;
using System.Windows;

namespace LiveDeck
{
    public partial class App : Application
    {
        private const string MutexName = @"Local\LiveDeck_SingleInstance_C84F9120";
        private const string ShowEventName = @"Local\LiveDeck_ShowWindow_C84F9120";

        private static Mutex _instanceMutex;
        private static EventWaitHandle _showWindowEvent;
        private static volatile bool _shutdownListener;
        private static bool _ownsMutex;

        private MainWindow _mainWindow;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Headless helper modes must run BEFORE loading mutex/UI
            if (e.Args != null && e.Args.Length >= 2 &&
                string.Equals(e.Args[0], "--mic-guard", StringComparison.OrdinalIgnoreCase))
            {
                int parentPid;
                if (int.TryParse(e.Args[1], out parentPid))
                {
                    MicGuardHelper.RunWatchdogMode(parentPid);
                }
                Environment.Exit(0);
                return;
            }
            if (e.Args != null && e.Args.Length >= 1 &&
                string.Equals(e.Args[0], "--restore-mic", StringComparison.OrdinalIgnoreCase))
            {
                NativeDllBootstrap.EnsureLoaded();
                MicGuardHelper.RestoreFromGuardFileIfVirtualCable();
                Environment.Exit(0);
                return;
            }
            if (e.Args != null && e.Args.Length >= 1 &&
                string.Equals(e.Args[0], "--self-test-update", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    UpdateService.SimulatedCurrentVersion = "4.2.0";
                    var info = UpdateService.CheckForUpdateAsync(System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                    if (!info.HasUpdate || !info.HasValidSha256)
                    {
                        Console.WriteLine("SELF_TEST_FAIL: hasUpdate=" + info.HasUpdate + " shaValid=" + info.HasValidSha256);
                        Environment.Exit(1);
                        return;
                    }
                    Console.WriteLine("SELF_TEST_CHECK_OK: " + info.VersionText + " size=" + info.Size + " src=" + info.SourceDisplay);
                    string staged = UpdateService.DownloadAndVerifyAsync(info, null, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                    Console.WriteLine("SELF_TEST_VERIFY_OK: " + staged);
                    string err;
                    if (!UpdateService.LaunchSelfReplaceScript(staged, out err, relaunchAfterReplace: false))
                    {
                        Console.WriteLine("SELF_TEST_FAIL: launch=" + (err ?? "unknown"));
                        Environment.Exit(1);
                        return;
                    }
                    Console.WriteLine("SELF_TEST_STAGED_OK");
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("SELF_TEST_FAIL: " + ex.Message);
                    Environment.Exit(1);
                }
                return;
            }

            if (e.Args != null)
            {
                for (int i = 0; i < e.Args.Length - 1; i++)
                {
                    if (string.Equals(e.Args[i], "--test-update-from", StringComparison.OrdinalIgnoreCase))
                    {
                        UpdateService.SimulatedCurrentVersion = e.Args[i + 1];
                        break;
                    }
                }
            }

            base.OnStartup(e);
            NativeDllBootstrap.EnsureLoaded();

            bool createdNew;
            _instanceMutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                try
                {
                    EventWaitHandle existingEvt;
                    if (EventWaitHandle.TryOpenExisting(ShowEventName, out existingEvt))
                    {
                        using (existingEvt) existingEvt.Set();
                    }
                }
                catch { }

                DarkDialog.Info(
                    null,
                    "LiveDeck 提示",
                    "LiveDeck 主播调音台已经在运行中，已为您唤起原有窗口。\n\n（如未看到窗口，请检查右下角系统托盘图标）");

                if (_instanceMutex != null)
                {
                    _instanceMutex.Dispose();
                    _instanceMutex = null;
                }
                Shutdown(0);
                return;
            }

            _ownsMutex = true;
            UpdateService.CleanupStaleUpdateFiles();
            _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

            AppDomain.CurrentDomain.UnhandledException += (s, args) => SafeCleanup();
            DispatcherUnhandledException += (s, args) => SafeCleanup();
            SessionEnding += (s, args) => SafeCleanup();

            _mainWindow = new MainWindow();
            MainWindow = _mainWindow;
            _mainWindow.Show();

            var listener = new Thread(() =>
            {
                while (!_shutdownListener)
                {
                    try
                    {
                        if (_showWindowEvent == null) break;
                        _showWindowEvent.WaitOne();
                        if (_shutdownListener) break;
                        var wnd = _mainWindow;
                        if (wnd != null)
                        {
                            wnd.Dispatcher.BeginInvoke(new Action(() => wnd.RestoreAndBringToFront()));
                        }
                    }
                    catch { break; }
                }
            })
            {
                IsBackground = true,
                Name = "LiveDeck_WakeListener"
            };
            listener.Start();
        }

        private void SafeCleanup()
        {
            try { AudioEngineNative.MMM_SfxStopAll(); } catch { }
            try { AudioEngineNative.MMM_PflStop(); } catch { }
            try { AudioEngineNative.MMM_RestoreProcessTreeVolumes(); } catch { }
            try { AudioEngineNative.MMM_DeckStop(); } catch { }
            try { AudioEngineNative.MMM_Stop(); } catch { }

            bool restoredOrVerified = false;
            try
            {
                if (_mainWindow != null)
                {
                    restoredOrVerified = _mainWindow.RestoreDefaultMicIfTakenOver();
                }
            }
            catch
            {
                restoredOrVerified = false;
            }

            if (!restoredOrVerified)
            {
                // Pure P/Invoke off-UI fallback; only disarms watchdog once restoration runs cleanly
                try { MicGuardHelper.RestoreFromGuardFileIfVirtualCable(); } catch { }
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            if (_ownsMutex)
            {
                SafeCleanup();
                _shutdownListener = true;
                try
                {
                    if (_showWindowEvent != null)
                    {
                        _showWindowEvent.Set();
                        _showWindowEvent.Dispose();
                        _showWindowEvent = null;
                    }
                }
                catch { }
                try
                {
                    if (_instanceMutex != null)
                    {
                        _instanceMutex.ReleaseMutex();
                        _instanceMutex.Dispose();
                        _instanceMutex = null;
                    }
                }
                catch { }
                _ownsMutex = false;
            }
            base.OnExit(e);
        }
    }
}
