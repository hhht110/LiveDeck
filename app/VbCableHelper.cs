using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace LiveDeck
{
    public static class VbCableHelper
    {
        public const string OfficialDownloadUrl = "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip";

        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new Guid("{00AAC56B-CD44-11d0-8CC2-00C04FC295EE}");

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;          // 2 = WTD_UI_NONE
            public uint fdwRevocationChecks; // 0 = WTD_REVOKE_NONE (works offline)
            public uint dwUnionChoice;       // 1 = WTD_CHOICE_FILE
            public IntPtr pFile;
            public uint dwStateAction;       // 1 = WTD_STATEACTION_VERIFY, 2 = WTD_STATEACTION_CLOSE
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
            public IntPtr pSignatureSettings;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

        public static bool VerifyAuthenticodeSignature(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                pcwszFilePath = filePath,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };
            IntPtr pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf(fileInfo));
            try
            {
                Marshal.StructureToPtr(fileInfo, pFileInfo, false);
                var data = new WINTRUST_DATA
                {
                    cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                    dwUIChoice = 2,          // WTD_UI_NONE
                    fdwRevocationChecks = 0, // WTD_REVOKE_NONE
                    dwUnionChoice = 1,       // WTD_CHOICE_FILE
                    pFile = pFileInfo,
                    dwStateAction = 1        // WTD_STATEACTION_VERIFY
                };
                int result = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
                data.dwStateAction = 2;      // WTD_STATEACTION_CLOSE
                WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref data);
                return result == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(pFileInfo);
            }
        }

        public static void ExtractZipSafely(string zipPath, string extractDir)
        {
            string fullRoot = Path.GetFullPath(extractDir);
            if (!fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString()))
                fullRoot += Path.DirectorySeparatorChar;

            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.FullName)) continue;
                    string destPath = Path.GetFullPath(Path.Combine(fullRoot, entry.FullName));
                    if (!destPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("驱动压缩包包含非法路径，已中止解压：" + entry.FullName);

                    if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\"))
                    {
                        Directory.CreateDirectory(destPath);
                        continue;
                    }
                    string parent = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    entry.ExtractToFile(destPath, overwrite: true);
                }
            }
        }

        private static byte[] ComputeFileSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
                return sha.ComputeHash(fs);
        }

        private static void CleanupOldRunDirs(string rootDir, string keepDir)
        {
            try
            {
                if (!Directory.Exists(rootDir)) return;
                foreach (var sub in Directory.GetDirectories(rootDir, "run_*"))
                {
                    if (string.Equals(sub, keepDir, StringComparison.OrdinalIgnoreCase)) continue;
                    try { Directory.Delete(sub, true); } catch { }
                }
            }
            catch { }
        }

        public static string GetInstallDir()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "LiveDeck", "vbcable");
        }

        public static async Task<string> ExtractEmbeddedOrDownloadAsync(IProgress<string> progress)
        {
            string dir = GetInstallDir();
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string runToken = "run_" + Guid.NewGuid().ToString("N").Substring(0, 12);
            string extractDir = Path.Combine(dir, runToken);
            string zipPath = Path.Combine(extractDir, "VBCABLE_Driver_Pack.zip");
            Directory.CreateDirectory(extractDir);
            CleanupOldRunDirs(dir, extractDir);

            byte[] expectedSetupSha256 = null;
            bool extracted = await Task.Run(() =>
            {
                var asm = Assembly.GetExecutingAssembly();
                string resName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("VBCABLE_Driver_Pack.zip", StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrEmpty(resName)) return false;
                if (progress != null) progress.Report("正在释放内置 VB-Cable 驱动...");
                using (var stream = asm.GetManifestResourceStream(resName))
                {
                    if (stream == null) return false;
                    using (var fs = File.Create(zipPath)) stream.CopyTo(fs);
                }
                return true;
            }).ConfigureAwait(false);

            if (!extracted)
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                if (progress != null) progress.Report("正在从官方下载 VB-Cable 驱动...");
                using (var client = new WebClient())
                {
                    await client.DownloadFileTaskAsync(new Uri(OfficialDownloadUrl), zipPath).ConfigureAwait(false);
                }
            }
            else
            {
                // Record exact SHA-256 of the embedded installer before extraction
                await Task.Run(() =>
                {
                    using (var archive = ZipFile.OpenRead(zipPath))
                    {
                        var exeEntry = archive.Entries.FirstOrDefault(e =>
                            string.Equals(Path.GetFileName(e.FullName), "VBCABLE_Setup_x64.exe", StringComparison.OrdinalIgnoreCase));
                        if (exeEntry != null)
                        {
                            using (var es = exeEntry.Open())
                            using (var sha = SHA256.Create())
                                expectedSetupSha256 = sha.ComputeHash(es);
                        }
                    }
                }).ConfigureAwait(false);
            }

            if (progress != null) progress.Report("正在解压驱动文件...");
            await Task.Run(() =>
            {
                ExtractZipSafely(zipPath, extractDir);
            }).ConfigureAwait(false);

            string setupExe = Path.Combine(extractDir, "VBCABLE_Setup_x64.exe");
            if (!File.Exists(setupExe))
            {
                string[] found = Directory.GetFiles(extractDir, "VBCABLE_Setup_x64.exe", SearchOption.AllDirectories);
                if (found.Length > 0) setupExe = found[0];
            }
            if (File.Exists(setupExe))
            {
                if (expectedSetupSha256 != null)
                {
                    byte[] actualSha = ComputeFileSha256(setupExe);
                    if (!actualSha.SequenceEqual(expectedSetupSha256))
                        throw new InvalidDataException("VB-Cable 安装程序完整性校验失败，已中止运行。");
                }
                if (!VerifyAuthenticodeSignature(setupExe))
                {
                    throw new InvalidDataException("VB-Cable 安装程序数字签名无效，已中止以管理员权限运行。");
                }
            }
            return File.Exists(setupExe) ? setupExe : extractDir;
        }

        public static async Task<bool> InstallSilentlyAndPreserveDefaultsAsync(IProgress<string> progress)
        {
            var renderBefore = AudioEngineNative.EnumDevices(false);
            var captureBefore = AudioEngineNative.EnumDevices(true);
            var prevRender = renderBefore.FirstOrDefault(d => d.IsDefault && !d.IsVirtualCable)
                             ?? renderBefore.FirstOrDefault(d => !d.IsVirtualCable);
            var prevCapture = captureBefore.FirstOrDefault(d => d.IsDefault && !d.IsVirtualCable)
                              ?? captureBefore.FirstOrDefault(d => !d.IsVirtualCable);
            string prevRenderId = prevRender != null ? prevRender.Id : string.Empty;
            string prevCaptureId = prevCapture != null ? prevCapture.Id : string.Empty;

            string setupPath = await ExtractEmbeddedOrDownloadAsync(progress).ConfigureAwait(false);
            if (!File.Exists(setupPath)) throw new FileNotFoundException("未找到 VBCABLE_Setup_x64.exe");

            if (progress != null) progress.Report("正在静默安装 VB-Cable（请在弹窗中允许管理员权限）...");
            await Task.Run(() =>
            {
                var psi = new ProcessStartInfo
                {
                    FileName = setupPath,
                    Arguments = "-i -h",
                    WorkingDirectory = Path.GetDirectoryName(setupPath),
                    UseShellExecute = true,
                    Verb = "runas"
                };
                using (var proc = Process.Start(psi))
                {
                    if (proc != null) proc.WaitForExit(60000);
                }
            }).ConfigureAwait(false);

            if (progress != null) progress.Report("正在等待虚拟声卡注册并恢复系统默认设备...");
            var renderAfter = AudioEngineNative.EnumDevices(false);
            var captureAfter = AudioEngineNative.EnumDevices(true);
            bool detected = false;
            for (int i = 0; i < 12; i++) // Poll up to 6s for slower PCs registering virtual audio endpoints
            {
                await Task.Delay(500).ConfigureAwait(false);
                renderAfter = AudioEngineNative.EnumDevices(false);
                captureAfter = AudioEngineNative.EnumDevices(true);
                if (renderAfter.Any(d => d.IsVirtualCable) || captureAfter.Any(d => d.IsVirtualCable))
                {
                    detected = true;
                    break;
                }
            }

            if (!string.IsNullOrEmpty(prevRenderId)) AudioEngineNative.SetDefaultDevice(prevRenderId);
            if (!string.IsNullOrEmpty(prevCaptureId)) AudioEngineNative.SetDefaultDevice(prevCaptureId);
            await Task.Delay(500).ConfigureAwait(false);

            renderAfter = AudioEngineNative.EnumDevices(false);
            captureAfter = AudioEngineNative.EnumDevices(true);
            if (renderAfter.Any(d => d.IsDefault && d.IsVirtualCable) && !string.IsNullOrEmpty(prevRenderId))
                AudioEngineNative.SetDefaultDevice(prevRenderId);
            if (captureAfter.Any(d => d.IsDefault && d.IsVirtualCable) && !string.IsNullOrEmpty(prevCaptureId))
                AudioEngineNative.SetDefaultDevice(prevCaptureId);

            AudioEngineNative.HideUnusedVbCable16ch();

            return detected || renderAfter.Any(d => d.IsVirtualCable) || captureAfter.Any(d => d.IsVirtualCable);
        }
    }
}
