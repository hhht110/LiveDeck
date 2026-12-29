using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace LiveDeck
{
    internal static class NativeDllBootstrap
    {
        private const string ResourceName = "LiveDeck.Assets.AudioEngine.dll";
        private const string DllFileName = "AudioEngine.dll";

        private static bool _loaded;
        private static readonly object Sync = new object();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetDllDirectoryW(string lpPathName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string lpLibFileName);

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            lock (Sync)
            {
                if (_loaded) return;

                try
                {
                    var asm = Assembly.GetExecutingAssembly();
                    using (var stream = asm.GetManifestResourceStream(ResourceName))
                    {
                        if (stream == null)
                        {
                            // Fallback for dev/debug builds where AudioEngine.dll sits next to the EXE
                            _loaded = true;
                            return;
                        }

                        byte[] dllBytes;
                        using (var ms = new MemoryStream())
                        {
                            stream.CopyTo(ms);
                            dllBytes = ms.ToArray();
                        }

                        string hash;
                        using (var sha = SHA256.Create())
                        {
                            byte[] digest = sha.ComputeHash(dllBytes);
                            hash = BitConverter.ToString(digest, 0, 8).Replace("-", "").ToLowerInvariant();
                        }

                        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                        string nativeRoot = Path.Combine(localAppData, "LiveDeck", "native");
                        string versionDir = Path.Combine(nativeRoot, hash);
                        string dllPath = Path.Combine(versionDir, DllFileName);

                        if (!Directory.Exists(versionDir))
                        {
                            Directory.CreateDirectory(versionDir);
                        }

                        bool needWrite = true;
                        if (File.Exists(dllPath))
                        {
                            try
                            {
                                var fi = new FileInfo(dllPath);
                                needWrite = (fi.Length != dllBytes.Length);
                            }
                            catch { needWrite = true; }
                        }

                        if (needWrite)
                        {
                            string tmpPath = dllPath + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
                            File.WriteAllBytes(tmpPath, dllBytes);
                            try
                            {
                                if (File.Exists(dllPath)) File.Delete(dllPath);
                                File.Move(tmpPath, dllPath);
                            }
                            catch
                            {
                                // Another instance may have just written it; clean temp file
                                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                            }
                        }

                        SetDllDirectoryW(versionDir);
                        IntPtr handle = LoadLibraryW(dllPath);
                        if (handle == IntPtr.Zero)
                        {
                            throw new InvalidOperationException("LoadLibraryW(AudioEngine.dll) 失败，Win32 错误码：" + Marshal.GetLastWin32Error());
                        }

                        TryCleanupOldVersions(nativeRoot, hash);
                        _loaded = true;
                    }
                }
                catch
                {
                    // Allow normal OS search path fallback if embedded extraction ever fails
                    _loaded = true;
                }
            }
        }

        private static void TryCleanupOldVersions(string nativeRoot, string keepHash)
        {
            try
            {
                if (!Directory.Exists(nativeRoot)) return;
                foreach (var dir in Directory.GetDirectories(nativeRoot))
                {
                    string name = Path.GetFileName(dir);
                    if (string.Equals(name, keepHash, StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(dir, true); } catch { }
                }
            }
            catch { }
        }
    }
}
