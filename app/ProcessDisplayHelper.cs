using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace LiveDeck
{
    public static class ProcessDisplayHelper
    {
        private static readonly Dictionary<string, string> FriendlyNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "cloudmusic.exe", "网易云音乐" },
                { "qqmusic.exe", "QQ音乐" },
                { "kugou.exe", "酷狗音乐" },
                { "kwmusic.exe", "酷我音乐" },
                { "spotify.exe", "Spotify 音乐" },
                { "yesplaymusic.exe", "YesPlayMusic" },
                { "lx-music-desktop.exe", "落雪音乐" },
                { "applemusic.exe", "Apple Music" },
                { "foobar2000.exe", "foobar2000" },
                { "potplayermini64.exe", "PotPlayer 播放器" },
                { "potplayermini.exe", "PotPlayer 播放器" },
                { "vlc.exe", "VLC 播放器" },
                { "bilibili.exe", "哔哩哔哩" },
                { "douyin.exe", "抖音" },
                { "chrome.exe", "Chrome 浏览器" },
                { "msedge.exe", "Edge 浏览器" },
                { "firefox.exe", "Firefox 浏览器" },
                { "wechat.exe", "微信" },
                { "weixin.exe", "微信" },
                { "qq.exe", "QQ" },
                { "discord.exe", "Discord" },
                { "yy.exe", "YY语音" },
                { "kook.exe", "KOOK 语音" },
                { "telegram.exe", "Telegram" }
            };

        private static readonly HashSet<string> MusicPlayerExes =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "cloudmusic.exe", "qqmusic.exe", "kugou.exe", "kwmusic.exe",
                "spotify.exe", "yesplaymusic.exe", "lx-music-desktop.exe",
                "applemusic.exe", "foobar2000.exe", "potplayermini64.exe",
                "potplayermini.exe", "vlc.exe", "bilibili.exe", "douyin.exe"
            };

        public static bool IsKnownMusicApp(string exeName)
        {
            return !string.IsNullOrEmpty(exeName) && MusicPlayerExes.Contains(exeName);
        }

        public static string GetFriendlyAppName(uint pid, string exeName)
        {
            if (string.IsNullOrWhiteSpace(exeName)) return "未知软件";
            string mapped;
            if (FriendlyNames.TryGetValue(exeName, out mapped)) return mapped;
            try
            {
                using (var proc = Process.GetProcessById((int)pid))
                {
                    var mod = proc.MainModule;
                    if (mod != null && mod.FileVersionInfo != null)
                    {
                        string desc = mod.FileVersionInfo.FileDescription;
                        if (!string.IsNullOrWhiteSpace(desc) && desc.Length <= 32 &&
                            !string.Equals(desc, exeName, StringComparison.OrdinalIgnoreCase))
                        {
                            return desc.Trim();
                        }
                    }
                }
            }
            catch { }
            try { return Path.GetFileNameWithoutExtension(exeName); }
            catch { return exeName; }
        }

        public static string FormatDisplayText(ProcessItem item)
        {
            string friendly = item.FriendlyName;
            string title = item.DisplayTitle ?? string.Empty;
            string exe = item.ProcessName ?? string.Empty;
            bool titleMeaningful = !string.IsNullOrWhiteSpace(title)
                && !string.Equals(title, exe, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(title, friendly, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(title, "no_active_wnd", StringComparison.OrdinalIgnoreCase);

            string body;
            if (titleMeaningful)
            {
                if (title.Length > 26) title = title.Substring(0, 26) + "…";
                body = string.Format("{0} · {1}", friendly, title);
            }
            else
            {
                body = string.Format("{0} ({1})", friendly, exe);
            }
            return item.IsPlayingAudio ? ("▶ " + body) : body;
        }
    }
}
