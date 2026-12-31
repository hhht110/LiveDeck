using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace LiveDeck
{
    public sealed class UpdateReleaseInfo
    {
        public string Tag { get; set; } = string.Empty;
        public string VersionText { get; set; } = string.Empty;
        public Version Version { get; set; } = new Version(0, 0, 0);
        public string Title { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public string PublishedAt { get; set; } = string.Empty;
        public string FileName { get; set; } = "LiveDeck.exe";
        public long Size { get; set; } = 0;
        public string Sha256 { get; set; } = string.Empty;
        public string DownloadUrl { get; set; } = string.Empty;
        public string GitHubDownloadUrl { get; set; } = string.Empty;
        public string ReleaseUrl { get; set; } = UpdateService.ReleasesPageUrl;
        public string SourceDisplay { get; set; } = "update.tiaoyin.cc.cd";
        public bool HasUpdate { get; set; }
        public bool HasValidSha256 => Sha256 != null && Sha256.Length == 64 && Regex.IsMatch(Sha256, "^[0-9A-Fa-f]{64}$");
    }

    public sealed class UpdateDownloadProgress
    {
        public long BytesReceived { get; set; }
        public long TotalBytes { get; set; }
        public double Percent { get; set; }
        public string StageText { get; set; } = string.Empty;
        public string SourceHost { get; set; } = string.Empty;
    }

    public static class UpdateService
    {
        public const string PrimaryLatestUrl = "https://update.tiaoyin.cc.cd/latest.json";
        public const string FallbackGitHubApiUrl = "https://api.github.com/repos/hhht110/LiveDeck/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/hhht110/LiveDeck/releases";
        public const string TargetAssetName = "LiveDeck.exe";

        private static readonly Regex Sha256Regex = new Regex(
            @"SHA-?256[^\r\n`]*`?([0-9A-Fa-f]{64})",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex WorkerDownloadPathRegex = new Regex(
            @"^/download/v\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?/LiveDeck\.exe$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Regex GitHubDownloadPathRegex = new Regex(
            @"^/hhht110/LiveDeck/releases/download/v\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?/LiveDeck\.exe$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
        private const uint WTD_UI_NONE = 2;
        private const uint WTD_REVOKE_NONE = 0;
        private const uint WTD_CHOICE_FILE = 1;
        private const uint WTD_STATEACTION_VERIFY = 1;
        private const uint WTD_STATEACTION_CLOSE = 2;
        private const uint WTD_REVOCATION_CHECK_NONE = 0x10;
        private const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x1000;
        private const int TRUST_CERT_E_UNTRUSTEDROOT = unchecked((int)0x800B0109);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_FILE_INFO
        {
            public uint cbStruct;
            public string pcwszFilePath;
            public IntPtr hFile;
            public IntPtr pgKnownSubject;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WINTRUST_DATA
        {
            public uint cbStruct;
            public IntPtr pPolicyCallbackData;
            public IntPtr pSIPClientData;
            public uint dwUIChoice;
            public uint fdwRevocationChecks;
            public uint dwUnionChoice;
            public IntPtr pFile;
            public uint dwStateAction;
            public IntPtr hWVTStateData;
            public IntPtr pwszURLReference;
            public uint dwProvFlags;
            public uint dwUIContext;
        }

        [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = false, CharSet = CharSet.Unicode)]
        private static extern int WinVerifyTrust(IntPtr hwnd, [MarshalAs(UnmanagedType.LPStruct)] Guid pgActionID, ref WINTRUST_DATA pWVTData);

        private static readonly HashSet<string> TrustedHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "update.tiaoyin.cc.cd",
            "github.com",
            "api.github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        private static readonly HttpClient Http;

        public static string SimulatedCurrentVersion { get; set; }

        static UpdateService()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            }
            catch { }

            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            Http = new HttpClient(handler)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("LiveDeck-Updater/1.0");
            Http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        }

        [DataContract]
        private sealed class WorkerLatestDto
        {
            [DataMember(Name = "tag")] public string Tag { get; set; }
            [DataMember(Name = "version")] public string Version { get; set; }
            [DataMember(Name = "title")] public string Title { get; set; }
            [DataMember(Name = "notes")] public string Notes { get; set; }
            [DataMember(Name = "published_at")] public string PublishedAt { get; set; }
            [DataMember(Name = "file")] public string File { get; set; }
            [DataMember(Name = "size")] public long? Size { get; set; }
            [DataMember(Name = "sha256")] public string Sha256 { get; set; }
            [DataMember(Name = "download_url")] public string DownloadUrl { get; set; }
            [DataMember(Name = "github_download_url")] public string GitHubDownloadUrl { get; set; }
            [DataMember(Name = "release_url")] public string ReleaseUrl { get; set; }
        }

        [DataContract]
        private sealed class GitHubAssetDto
        {
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "size")] public long Size { get; set; }
            [DataMember(Name = "browser_download_url")] public string BrowserDownloadUrl { get; set; }
        }

        [DataContract]
        private sealed class GitHubReleaseDto
        {
            [DataMember(Name = "tag_name")] public string TagName { get; set; }
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "body")] public string Body { get; set; }
            [DataMember(Name = "published_at")] public string PublishedAt { get; set; }
            [DataMember(Name = "html_url")] public string HtmlUrl { get; set; }
            [DataMember(Name = "assets")] public GitHubAssetDto[] Assets { get; set; }
        }

        public static Version GetCurrentVersion()
        {
            Version sim;
            if (!string.IsNullOrWhiteSpace(SimulatedCurrentVersion) &&
                TryParseVersion(SimulatedCurrentVersion, out sim))
            {
                return sim;
            }

            Version raw = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(4, 3, 0, 0);
            int major = Math.Max(0, raw.Major);
            int minor = Math.Max(0, raw.Minor);
            int build = Math.Max(0, raw.Build);
            return new Version(major, minor, build);
        }

        public static string GetCurrentVersionDisplay()
        {
            Version v = GetCurrentVersion();
            return "v" + v.Major + "." + v.Minor + "." + v.Build;
        }

        public static bool TryParseVersion(string text, out Version version)
        {
            version = null;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string s = text.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(1);
            int dash = s.IndexOf('-');
            if (dash > 0) s = s.Substring(0, dash);
            int plus = s.IndexOf('+');
            if (plus > 0) s = s.Substring(0, plus);

            Version parsed;
            if (!Version.TryParse(s, out parsed)) return false;
            int major = Math.Max(0, parsed.Major);
            int minor = Math.Max(0, parsed.Minor);
            int build = Math.Max(0, parsed.Build);
            version = new Version(major, minor, build);
            return true;
        }

        public static bool IsTrustedHttpsUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
            return TrustedHosts.Contains(uri.Host);
        }

        public static bool IsTrustedDownloadUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
            if (string.Equals(uri.Host, "update.tiaoyin.cc.cd", StringComparison.OrdinalIgnoreCase))
                return WorkerDownloadPathRegex.IsMatch(uri.AbsolutePath);
            if (string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
                return GitHubDownloadPathRegex.IsMatch(uri.AbsolutePath);
            return false;
        }

        public static bool IsTrustedReleasePageUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
            return string.Equals(uri.Host, "github.com", StringComparison.OrdinalIgnoreCase) &&
                   uri.AbsolutePath.StartsWith("/hhht110/LiveDeck/releases", StringComparison.OrdinalIgnoreCase);
        }

        public static bool VerifyAuthenticodeIntegrity(string filePath, out int trustStatus)
        {
            trustStatus = -1;
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return false;

            IntPtr pFileInfo = IntPtr.Zero;
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)),
                pcwszFilePath = filePath,
                hFile = IntPtr.Zero,
                pgKnownSubject = IntPtr.Zero
            };
            var wvtData = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf(typeof(WINTRUST_DATA)),
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_NONE,
                dwUnionChoice = WTD_CHOICE_FILE,
                dwStateAction = WTD_STATEACTION_VERIFY,
                dwProvFlags = WTD_REVOCATION_CHECK_NONE | WTD_CACHE_ONLY_URL_RETRIEVAL
            };

            try
            {
                pFileInfo = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)));
                Marshal.StructureToPtr(fileInfo, pFileInfo, false);
                wvtData.pFile = pFileInfo;

                trustStatus = WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wvtData);

                wvtData.dwStateAction = WTD_STATEACTION_CLOSE;
                WinVerifyTrust(IntPtr.Zero, WINTRUST_ACTION_GENERIC_VERIFY_V2, ref wvtData);

                // Accept ERROR_SUCCESS (0) or CERT_E_UNTRUSTEDROOT (expected for self-signed cert on user PCs).
                // Reject TRUST_E_BAD_DIGEST (tampered), TRUST_E_NOSIGNATURE (unsigned), and all other errors.
                return trustStatus == 0 || trustStatus == TRUST_CERT_E_UNTRUSTEDROOT;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (pFileInfo != IntPtr.Zero)
                {
                    Marshal.DestroyStructure(pFileInfo, typeof(WINTRUST_FILE_INFO));
                    Marshal.FreeHGlobal(pFileInfo);
                }
            }
        }

        public static byte[] TryGetSignerCertRawData(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
                var cert = X509Certificate.CreateFromSignedFile(filePath);
                return cert != null ? cert.GetRawCertData() : null;
            }
            catch
            {
                return null;
            }
        }

        public static void VerifyDownloadedPublisherPin(string currentExePath, string stagedFilePath)
        {
            byte[] currentCertRaw = TryGetSignerCertRawData(currentExePath);
            if (currentCertRaw == null || currentCertRaw.Length == 0)
            {
                // Dev/unsigned local build: skip pinning
                return;
            }

            int trustStatus;
            if (!VerifyAuthenticodeIntegrity(stagedFilePath, out trustStatus))
            {
                throw new InvalidOperationException(
                    "更新文件数字签名校验失败（错误码 0x" + trustStatus.ToString("X8") + "，签名无效或文件已被篡改），已自动丢弃以保护安全。");
            }

            byte[] stagedCertRaw = TryGetSignerCertRawData(stagedFilePath);
            if (stagedCertRaw == null || !stagedCertRaw.SequenceEqual(currentCertRaw))
            {
                throw new InvalidOperationException(
                    "更新文件发布者证书与当前官方程序不一致（疑似更新源被劫持），已自动丢弃以保护安全。");
            }
        }

        private static T DeserializeJson<T>(string json) where T : class
        {
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            using (var ms = new MemoryStream(bytes))
            {
                var serializer = new DataContractJsonSerializer(typeof(T));
                return serializer.ReadObject(ms) as T;
            }
        }

        private static string ParseSha256FromBody(string body)
        {
            if (string.IsNullOrEmpty(body)) return string.Empty;
            var m = Sha256Regex.Match(body);
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : string.Empty;
        }

        public static string GetCurrentExecutablePath()
        {
            string entry = null;
            try { entry = Assembly.GetEntryAssembly()?.Location; } catch { }
            if (!string.IsNullOrWhiteSpace(entry) && File.Exists(entry))
                return entry;
            return Process.GetCurrentProcess().MainModule.FileName;
        }

        public static string FormatMarkdownNotesForDisplay(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string text = raw.Replace("\r\n", "\n").Replace("\r", "\n");

            // Remove redundant download/hash section (already shown cleanly in UpdateWindow header/footer)
            int cutIdx = text.IndexOf("\n## 下载与校验信息", StringComparison.OrdinalIgnoreCase);
            if (cutIdx < 0) cutIdx = text.IndexOf("## 下载与校验信息", StringComparison.OrdinalIgnoreCase);
            if (cutIdx >= 0) text = text.Substring(0, cutIdx);

            string[] lines = text.Split('\n');
            var result = new List<string>(lines.Length);
            bool lastBlank = true;

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].TrimEnd();
                string trimmed = line.Trim();

                if (trimmed.Length == 0 || trimmed == "---" || trimmed == "***")
                {
                    if (!lastBlank && result.Count > 0)
                    {
                        result.Add(string.Empty);
                        lastBlank = true;
                    }
                    continue;
                }

                // Strip inline markdown links, angle-bracket URLs, bold markers, and backticks
                string clean = Regex.Replace(trimmed, @"\[([^\]]+)\]\(([^)]+)\)", "$1");
                clean = Regex.Replace(clean, @"<(https?://[^>]+)>", "$1");
                clean = clean.Replace("**", string.Empty).Replace("`", string.Empty);

                if (clean.StartsWith("### "))
                {
                    result.Add("▪ " + clean.Substring(4).Trim());
                }
                else if (clean.StartsWith("## "))
                {
                    result.Add("▍ " + clean.Substring(3).Trim());
                }
                else if (clean.StartsWith("# "))
                {
                    result.Add("▍ " + clean.Substring(2).Trim());
                }
                else if (line.StartsWith("  - ") || line.StartsWith("  * ") || line.StartsWith("    - "))
                {
                    result.Add("   · " + clean.Substring(2).Trim());
                }
                else if (clean.StartsWith("- ") || clean.StartsWith("* "))
                {
                    result.Add("• " + clean.Substring(2).Trim());
                }
                else if (clean.StartsWith("> "))
                {
                    result.Add("提示：" + clean.Substring(2).Trim());
                }
                else
                {
                    result.Add(clean);
                }
                lastBlank = false;
            }

            while (result.Count > 0 && result[result.Count - 1].Length == 0)
                result.RemoveAt(result.Count - 1);

            return string.Join("\n", result);
        }

        public static string FormatPublishedDate(string iso)
        {
            if (string.IsNullOrWhiteSpace(iso)) return string.Empty;
            DateTimeOffset dto;
            if (DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out dto))
            {
                return dto.ToLocalTime().ToString("yyyy-MM-dd");
            }
            return iso;
        }

        public static string FormatSizeMb(long bytes)
        {
            if (bytes <= 0) return "未知";
            return (bytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " MB";
        }

        public static async Task<UpdateReleaseInfo> CheckForUpdateAsync(CancellationToken ct)
        {
            string primaryError = null;
            try
            {
                var info = await FetchFromWorkerAsync(ct).ConfigureAwait(false);
                if (info != null) return info;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                primaryError = ex.Message;
            }

            try
            {
                var fallback = await FetchFromGitHubApiAsync(ct).ConfigureAwait(false);
                if (fallback != null) return fallback;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "无法连接更新源（主源：" + (primaryError ?? "异常") + "；GitHub 备源：" + ex.Message + "）");
            }

            throw new InvalidOperationException("未能获取到有效的版本信息，请稍后重试。");
        }

        private static async Task<UpdateReleaseInfo> FetchFromWorkerAsync(CancellationToken ct)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(TimeSpan.FromSeconds(12));
                using (var resp = await Http.GetAsync(PrimaryLatestUrl, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                        throw new InvalidOperationException("HTTP " + (int)resp.StatusCode);

                    string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var dto = DeserializeJson<WorkerLatestDto>(json);
                    if (dto == null) return null;

                    Version ver;
                    string verStr = !string.IsNullOrWhiteSpace(dto.Version) ? dto.Version : dto.Tag;
                    if (!TryParseVersion(verStr, out ver))
                        throw new InvalidOperationException("版本号格式无效");

                    string tag = !string.IsNullOrWhiteSpace(dto.Tag) ? dto.Tag.Trim() : ("v" + ver.Major + "." + ver.Minor + "." + ver.Build);
                    string dl = IsTrustedDownloadUrl(dto.DownloadUrl) ? dto.DownloadUrl : string.Empty;
                    string ghDl = IsTrustedDownloadUrl(dto.GitHubDownloadUrl) ? dto.GitHubDownloadUrl : string.Empty;
                    string relUrl = IsTrustedReleasePageUrl(dto.ReleaseUrl) ? dto.ReleaseUrl : ReleasesPageUrl;

                    Version current = GetCurrentVersion();
                    return new UpdateReleaseInfo
                    {
                        Tag = tag,
                        VersionText = "v" + ver.Major + "." + ver.Minor + "." + ver.Build,
                        Version = ver,
                        Title = string.IsNullOrWhiteSpace(dto.Title) ? ("LiveDeck " + tag) : dto.Title,
                        Notes = dto.Notes ?? string.Empty,
                        PublishedAt = dto.PublishedAt ?? string.Empty,
                        FileName = TargetAssetName,
                        Size = dto.Size ?? 0,
                        Sha256 = (dto.Sha256 ?? string.Empty).Trim().ToUpperInvariant(),
                        DownloadUrl = dl,
                        GitHubDownloadUrl = ghDl,
                        ReleaseUrl = relUrl,
                        SourceDisplay = "update.tiaoyin.cc.cd",
                        HasUpdate = ver > current
                    };
                }
            }
        }

        private static async Task<UpdateReleaseInfo> FetchFromGitHubApiAsync(CancellationToken ct)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(TimeSpan.FromSeconds(12));
                using (var req = new HttpRequestMessage(HttpMethod.Get, FallbackGitHubApiUrl))
                {
                    req.Headers.Accept.Clear();
                    req.Headers.Accept.ParseAdd("application/vnd.github+json");
                    using (var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseContentRead, cts.Token).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                            throw new InvalidOperationException("HTTP " + (int)resp.StatusCode);

                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var dto = DeserializeJson<GitHubReleaseDto>(json);
                        if (dto == null || string.IsNullOrWhiteSpace(dto.TagName))
                            throw new InvalidOperationException("GitHub 返回数据为空");

                        Version ver;
                        if (!TryParseVersion(dto.TagName, out ver))
                            throw new InvalidOperationException("版本号格式无效");

                        GitHubAssetDto asset = null;
                        if (dto.Assets != null)
                        {
                            for (int i = 0; i < dto.Assets.Length; i++)
                            {
                                if (dto.Assets[i] != null &&
                                    string.Equals(dto.Assets[i].Name, TargetAssetName, StringComparison.OrdinalIgnoreCase))
                                {
                                    asset = dto.Assets[i];
                                    break;
                                }
                            }
                        }

                        string ghDl = (asset != null && IsTrustedDownloadUrl(asset.BrowserDownloadUrl))
                            ? asset.BrowserDownloadUrl
                            : string.Empty;
                        string relUrl = IsTrustedReleasePageUrl(dto.HtmlUrl) ? dto.HtmlUrl : ReleasesPageUrl;

                        Version current = GetCurrentVersion();
                        return new UpdateReleaseInfo
                        {
                            Tag = dto.TagName.Trim(),
                            VersionText = "v" + ver.Major + "." + ver.Minor + "." + ver.Build,
                            Version = ver,
                            Title = string.IsNullOrWhiteSpace(dto.Name) ? ("LiveDeck " + dto.TagName.Trim()) : dto.Name,
                            Notes = dto.Body ?? string.Empty,
                            PublishedAt = dto.PublishedAt ?? string.Empty,
                            FileName = TargetAssetName,
                            Size = asset != null ? asset.Size : 0,
                            Sha256 = ParseSha256FromBody(dto.Body),
                            DownloadUrl = ghDl,
                            GitHubDownloadUrl = ghDl,
                            ReleaseUrl = relUrl,
                            SourceDisplay = "GitHub 官方",
                            HasUpdate = ver > current
                        };
                    }
                }
            }
        }

        public static async Task<string> DownloadAndVerifyAsync(
            UpdateReleaseInfo info,
            IProgress<UpdateDownloadProgress> progress,
            CancellationToken ct)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            if (!info.HasValidSha256)
            {
                throw new InvalidOperationException("该版本缺少有效的 SHA-256 校验值，已拒绝自动替换，请前往 GitHub 页面手动下载。");
            }

            string currentExe = GetCurrentExecutablePath();
            string exeDir = Path.GetDirectoryName(currentExe);
            if (string.IsNullOrEmpty(exeDir))
                throw new InvalidOperationException("无法确定当前程序所在目录。");

            // Check write permission before starting download
            string probePath = Path.Combine(exeDir, ".livedeck_write_probe_" + Guid.NewGuid().ToString("N"));
            try
            {
                File.WriteAllText(probePath, "ok");
                File.Delete(probePath);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("当前程序目录没有写入权限（" + exeDir + "），请将软件移至普通目录或右键管理员运行后重试。\n详情：" + ex.Message);
            }

            string stagedPath = currentExe + ".update.tmp";
            SafeDeleteFile(stagedPath);

            var candidates = new List<string>();
            if (IsTrustedDownloadUrl(info.DownloadUrl))
                candidates.Add(info.DownloadUrl);
            if (IsTrustedDownloadUrl(info.GitHubDownloadUrl) &&
                !string.Equals(info.GitHubDownloadUrl, info.DownloadUrl, StringComparison.OrdinalIgnoreCase))
            {
                candidates.Add(info.GitHubDownloadUrl);
            }
            if (candidates.Count == 0)
            {
                throw new InvalidOperationException("未找到受信任的 HTTPS 下载地址。");
            }

            Exception lastError = null;
            bool downloaded = false;

            for (int i = 0; i < candidates.Count; i++)
            {
                string url = candidates[i];
                string host = new Uri(url).Host;
                try
                {
                    await DownloadFileStreamAsync(url, host, stagedPath, info.Size, progress, ct).ConfigureAwait(false);
                    downloaded = true;
                    break;
                }
                catch (OperationCanceledException)
                {
                    SafeDeleteFile(stagedPath);
                    throw;
                }
                catch (Exception ex)
                {
                    SafeDeleteFile(stagedPath);
                    lastError = ex;
                }
            }

            if (!downloaded)
            {
                throw new InvalidOperationException("下载更新失败：" + (lastError != null ? lastError.Message : "未知错误"));
            }

            // Mandatory integrity verification
            progress?.Report(new UpdateDownloadProgress
            {
                BytesReceived = info.Size,
                TotalBytes = info.Size,
                Percent = 100.0,
                StageText = "正在校验文件完整性与 SHA-256..."
            });

            try
            {
                var fi = new FileInfo(stagedPath);
                if (!fi.Exists || fi.Length < 1024 * 1024 || fi.Length > 60 * 1024 * 1024)
                {
                    throw new InvalidOperationException("下载文件大小异常（" + fi.Length + " 字节）。");
                }
                if (info.Size > 0 && fi.Length != info.Size)
                {
                    throw new InvalidOperationException("下载文件大小与官方不一致（本地 " + fi.Length + " / 预期 " + info.Size + " 字节）。");
                }

                using (var fs = File.OpenRead(stagedPath))
                {
                    int b0 = fs.ReadByte();
                    int b1 = fs.ReadByte();
                    if (b0 != 0x4D || b1 != 0x5A)
                    {
                        throw new InvalidOperationException("下载文件不是有效的 Windows 可执行文件（PE 头校验失败）。");
                    }
                    fs.Position = 0;
                    using (var sha = SHA256.Create())
                    {
                        byte[] hash = sha.ComputeHash(fs);
                        string actualHex = BitConverter.ToString(hash).Replace("-", string.Empty).ToUpperInvariant();
                        if (!string.Equals(actualHex, info.Sha256, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidOperationException("SHA-256 校验不匹配，已自动丢弃更新文件以确保安全。");
                        }
                    }
                }

                // Anti-domain-hijack: verify Authenticode signature integrity + exact publisher cert pinning
                progress?.Report(new UpdateDownloadProgress
                {
                    BytesReceived = info.Size,
                    TotalBytes = info.Size,
                    Percent = 100.0,
                    StageText = "正在校验官方数字签名..."
                });
                VerifyDownloadedPublisherPin(currentExe, stagedPath);
            }
            catch
            {
                SafeDeleteFile(stagedPath);
                throw;
            }

            return stagedPath;
        }

        private static async Task DownloadFileStreamAsync(
            string url,
            string host,
            string targetPath,
            long expectedSize,
            IProgress<UpdateDownloadProgress> progress,
            CancellationToken ct)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(TimeSpan.FromMinutes(5));
                using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false))
                {
                    if (!resp.IsSuccessStatusCode)
                        throw new InvalidOperationException(host + " 返回 HTTP " + (int)resp.StatusCode);

                    Uri finalUri = resp.RequestMessage != null ? resp.RequestMessage.RequestUri : null;
                    if (finalUri != null && (!string.Equals(finalUri.Scheme, "https", StringComparison.OrdinalIgnoreCase) || !TrustedHosts.Contains(finalUri.Host)))
                        throw new InvalidOperationException("检测到异常重定向目标（" + finalUri.Host + "），已拦截下载。");

                    long total = resp.Content.Headers.ContentLength ?? expectedSize;
                    long received = 0;
                    var buffer = new byte[65536];
                    long lastReportTicks = 0;

                    progress?.Report(new UpdateDownloadProgress
                    {
                        BytesReceived = 0,
                        TotalBytes = total,
                        Percent = 0,
                        SourceHost = host,
                        StageText = "正在从 " + host + " 下载..."
                    });

                    using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var dst = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536, useAsync: true))
                    {
                        while (true)
                        {
                            int n = await src.ReadAsync(buffer, 0, buffer.Length, cts.Token).ConfigureAwait(false);
                            if (n <= 0) break;
                            await dst.WriteAsync(buffer, 0, n, cts.Token).ConfigureAwait(false);
                            received += n;

                            long now = Environment.TickCount & int.MaxValue;
                            if (now - lastReportTicks >= 80 || (total > 0 && received >= total))
                            {
                                lastReportTicks = now;
                                double pct = total > 0 ? Math.Min(100.0, (received * 100.0) / total) : 0;
                                progress?.Report(new UpdateDownloadProgress
                                {
                                    BytesReceived = received,
                                    TotalBytes = total,
                                    Percent = pct,
                                    SourceHost = host,
                                    StageText = "正在从 " + host + " 下载..."
                                });
                            }
                        }
                    }
                }
            }
        }

        private static string EscapePsSingleQuoted(string value)
        {
            return (value ?? string.Empty).Replace("'", "''");
        }

        public static bool LaunchSelfReplaceScript(string stagedFilePath, out string error, bool relaunchAfterReplace = true)
        {
            error = null;
            try
            {
                if (string.IsNullOrWhiteSpace(stagedFilePath) || !File.Exists(stagedFilePath))
                {
                    error = "未找到已校验的更新文件。";
                    return false;
                }

                string targetExe = GetCurrentExecutablePath();
                string exeDir = Path.GetDirectoryName(targetExe);
                string backupExe = targetExe + ".bak";
                int pid = Process.GetCurrentProcess().Id;

                string scriptPath = Path.Combine(Path.GetTempPath(), "livedeck_update_" + Guid.NewGuid().ToString("N") + ".ps1");
                var sb = new StringBuilder();
                sb.AppendLine("$ErrorActionPreference = 'Stop'");
                sb.AppendLine("$parentPid = " + pid);
                sb.AppendLine("$targetExe = '" + EscapePsSingleQuoted(targetExe) + "'");
                sb.AppendLine("$stagedExe = '" + EscapePsSingleQuoted(stagedFilePath) + "'");
                sb.AppendLine("$backupExe = '" + EscapePsSingleQuoted(backupExe) + "'");
                sb.AppendLine("$exeDir = '" + EscapePsSingleQuoted(exeDir) + "'");
                sb.AppendLine("for ($i = 0; $i -lt 80; $i++) {");
                sb.AppendLine("  if (-not (Get-Process -Id $parentPid -ErrorAction SilentlyContinue)) { break }");
                sb.AppendLine("  Start-Sleep -Milliseconds 250");
                sb.AppendLine("}");
                sb.AppendLine("Start-Sleep -Milliseconds 250");
                sb.AppendLine("$replaced = $false");
                sb.AppendLine("for ($attempt = 0; $attempt -lt 20; $attempt++) {");
                sb.AppendLine("  try {");
                sb.AppendLine("    if (Test-Path -LiteralPath $backupExe) { Remove-Item -LiteralPath $backupExe -Force -ErrorAction SilentlyContinue }");
                sb.AppendLine("    if (Test-Path -LiteralPath $targetExe) { Move-Item -LiteralPath $targetExe -Destination $backupExe -Force }");
                sb.AppendLine("    try {");
                sb.AppendLine("      Move-Item -LiteralPath $stagedExe -Destination $targetExe -Force");
                sb.AppendLine("      $replaced = $true");
                sb.AppendLine("      break");
                sb.AppendLine("    } catch {");
                sb.AppendLine("      if ((Test-Path -LiteralPath $backupExe) -and -not (Test-Path -LiteralPath $targetExe)) {");
                sb.AppendLine("        Move-Item -LiteralPath $backupExe -Destination $targetExe -Force -ErrorAction SilentlyContinue");
                sb.AppendLine("      }");
                sb.AppendLine("      throw");
                sb.AppendLine("    }");
                sb.AppendLine("  } catch {");
                sb.AppendLine("    Start-Sleep -Milliseconds 250");
                sb.AppendLine("  }");
                sb.AppendLine("}");
                sb.AppendLine("if ($replaced) {");
                if (relaunchAfterReplace)
                {
                    sb.AppendLine("  Start-Sleep -Milliseconds 300");
                    sb.AppendLine("  Start-Process -FilePath $targetExe -WorkingDirectory $exeDir");
                    sb.AppendLine("  Start-Sleep -Milliseconds 600");
                }
                sb.AppendLine("  Remove-Item -LiteralPath $backupExe -Force -ErrorAction SilentlyContinue");
                sb.AppendLine("}");
                sb.AppendLine("Remove-Item -LiteralPath $MyInvocation.MyCommand.Path -Force -ErrorAction SilentlyContinue");

                File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(true));

                var psi = new ProcessStartInfo
                {
                    FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + scriptPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static void CleanupStaleUpdateFiles()
        {
            try
            {
                string currentExe = GetCurrentExecutablePath();
                SafeDeleteFile(currentExe + ".bak");
                SafeDeleteFile(currentExe + ".update.tmp");
                string exeDir = Path.GetDirectoryName(currentExe);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    SafeDeleteFile(Path.Combine(exeDir, "LiveDeck.exe.bak"));
                    SafeDeleteFile(Path.Combine(exeDir, "LiveDeck.update.tmp"));
                }
            }
            catch { }
        }

        private static void SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }
    }
}
