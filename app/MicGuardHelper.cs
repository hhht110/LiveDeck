using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace LiveDeck
{
    internal static class MicGuardHelper
    {
        private const string RunOnceKeyPath = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
        private const string RunOnceValueName = "LiveDeckMicRestore";
        private const uint SYNCHRONIZE = 0x00100000;
        private const uint INFINITE = 0xFFFFFFFF;

        private static readonly object GuardSync = new object();
        private static Process _guardProcess;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        public static string GetGuardFilePath()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "LiveDeck", "mic_guard.txt");
        }

        public static string ReadSavedOriginalMicId()
        {
            try
            {
                string path = GetGuardFilePath();
                if (!File.Exists(path)) return string.Empty;
                using (var sr = new StreamReader(path, Encoding.UTF8))
                {
                    string line = sr.ReadLine();
                    return string.IsNullOrWhiteSpace(line) ? string.Empty : line.Trim();
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public static void Arm(string origMicId)
        {
            if (string.IsNullOrWhiteSpace(origMicId)) return;

            lock (GuardSync)
            {
                try
                {
                    string path = GetGuardFilePath();
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }
                    File.WriteAllText(path, origMicId.Trim(), Encoding.UTF8);
                }
                catch { }

                try
                {
                    string exePath = Process.GetCurrentProcess().MainModule.FileName;
                    using (var key = Registry.CurrentUser.CreateSubKey(RunOnceKeyPath))
                    {
                        if (key != null)
                        {
                            key.SetValue(RunOnceValueName, string.Format("\"{0}\" --restore-mic", exePath), RegistryValueKind.String);
                        }
                    }
                }
                catch { }

                StopGuardProcessLocked();
                try
                {
                    string exePath = Process.GetCurrentProcess().MainModule.FileName;
                    int myPid = Process.GetCurrentProcess().Id;
                    var psi = new ProcessStartInfo
                    {
                        FileName = exePath,
                        Arguments = "--mic-guard " + myPid,
                        WorkingDirectory = Path.GetDirectoryName(exePath),
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    _guardProcess = Process.Start(psi);
                }
                catch { }
            }
        }

        public static void Disarm()
        {
            lock (GuardSync)
            {
                DeleteGuardFileAndRunOnce();
                StopGuardProcessLocked();
            }
        }

        private static void StopGuardProcessLocked()
        {
            if (_guardProcess == null) return;
            try
            {
                if (!_guardProcess.HasExited)
                {
                    _guardProcess.Kill();
                    _guardProcess.WaitForExit(1000);
                }
            }
            catch { }
            finally
            {
                try { _guardProcess.Dispose(); } catch { }
                _guardProcess = null;
            }
        }

        private static void DeleteGuardFileAndRunOnce()
        {
            try
            {
                string path = GetGuardFilePath();
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }

            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunOnceKeyPath, true))
                {
                    if (key != null && key.GetValue(RunOnceValueName) != null)
                    {
                        key.DeleteValue(RunOnceValueName, false);
                    }
                }
            }
            catch { }
        }

        public static bool RestoreFromGuardFileIfVirtualCable()
        {
            string origMicId = ReadSavedOriginalMicId();
            bool restored = false;
            try
            {
                if (!string.IsNullOrEmpty(origMicId))
                {
                    string curDefId = AudioEngineNative.GetDefaultDeviceId(true);
                    var capDevices = AudioEngineNative.EnumDevices(true);
                    bool curIsVirtual = capDevices.Any(d =>
                        d.IsVirtualCable &&
                        !string.IsNullOrEmpty(curDefId) &&
                        string.Equals(d.Id, curDefId, StringComparison.OrdinalIgnoreCase));

                    if (curIsVirtual)
                    {
                        restored = AudioEngineNative.SetDefaultDevice(origMicId);
                    }
                }
            }
            catch { }
            finally
            {
                DeleteGuardFileAndRunOnce();
            }
            return restored;
        }

        public static void RunWatchdogMode(int parentPid)
        {
            if (parentPid <= 0) return;

            IntPtr hParent = OpenProcess(SYNCHRONIZE, false, parentPid);
            if (hParent != IntPtr.Zero)
            {
                try
                {
                    // Zero-CPU kernel wait until main LiveDeck process terminates
                    WaitForSingleObject(hParent, INFINITE);
                }
                finally
                {
                    CloseHandle(hParent);
                }
            }

            // If guard file still exists after parent died, parent exited uncleanly (crash / force-kill)
            if (File.Exists(GetGuardFilePath()))
            {
                NativeDllBootstrap.EnsureLoaded();
                RestoreFromGuardFileIfVirtualCable();
            }
        }
    }
}
