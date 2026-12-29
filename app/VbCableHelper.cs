using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;

namespace LiveDeck
{
    public static class VbCableHelper
    {
        public const string OfficialDownloadUrl = "https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip";

        public static string GetInstallDir()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "LiveDeck", "vbcable");
        }

        public static async Task<string> ExtractEmbeddedOrDownloadAsync(IProgress<string> progress)
        {
            string dir = GetInstallDir();
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string zipPath = Path.Combine(dir, "VBCABLE_Driver_Pack.zip");
            string extractDir = Path.Combine(dir, "extracted");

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

            if (progress != null) progress.Report("正在解压驱动文件...");
            await Task.Run(() =>
            {
                if (Directory.Exists(extractDir))
                {
                    try { Directory.Delete(extractDir, true); } catch { }
                }
                Directory.CreateDirectory(extractDir);
                ZipFile.ExtractToDirectory(zipPath, extractDir);
            }).ConfigureAwait(false);

            string setupExe = Path.Combine(extractDir, "VBCABLE_Setup_x64.exe");
            if (!File.Exists(setupExe))
            {
                string[] found = Directory.GetFiles(extractDir, "VBCABLE_Setup_x64.exe", SearchOption.AllDirectories);
                if (found.Length > 0) setupExe = found[0];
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
