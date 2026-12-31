using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace LiveDeck
{
    public sealed class DeviceAliasEntry
    {
        public string DeviceId { get; set; } = string.Empty;
        public string Kind { get; set; } = "KBD"; // "KBD" or "MOUSE"
        public int Index { get; set; } = 1;       // 1, 2, 3...
    }

    public sealed class SongSlotConfig
    {
        public string FilePath { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public uint HotkeyModifiers { get; set; } = 0; // MOD_ALT=1, MOD_CONTROL=2, MOD_SHIFT=4
        public uint HotkeyVk { get; set; } = 0;        // Win32 Virtual-Key code (0 = unbound)
        public string HotkeyLabel { get; set; } = string.Empty;
        public string HotkeyDeviceId { get; set; } = string.Empty;    // 绑定物理输入设备硬件路径 (空=通用默认)
        public string HotkeyDeviceLabel { get; set; } = string.Empty; // 短设备标签，如 键1 / 键2 / 鼠1
        public int StartPositionMs { get; set; } = 0; // 自定义起点（毫秒），0 表示从头播放
        public int EndPositionMs { get; set; } = 0;   // 无损裁剪终点（毫秒），0 表示播至完整结尾
        public int IntroEndMs { get; set; } = 0;      // 前奏/高潮标记点（毫秒），0 表示未标记
        public int DurationMs { get; set; } = 0;      // 缓存的歌曲总时长（毫秒）
        public string WaveformB64 { get; set; } = string.Empty; // Base64 编码的 byte[] 波形峰值缓存
        public long WaveformFileSize { get; set; } = 0;         // 用于校验文件是否被替换
        public float TrackLufs { get; set; } = 0f;              // 缓存的 EBU R128 LUFS 响度值（0 = 未测）
        public float LoudnessGain { get; set; } = 1.0f;         // 对齐 -14 LUFS 的线性增益补偿
        public long LoudnessFileSize { get; set; } = 0;         // 用于校验文件是否被替换

        public void AssignDefaultNumpadKey(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < 9)
            {
                HotkeyModifiers = 0;
                HotkeyVk = (uint)(0x61 + slotIndex); // VK_NUMPAD1..VK_NUMPAD9
                HotkeyLabel = "Num" + (slotIndex + 1);
                HotkeyDeviceId = string.Empty;
                HotkeyDeviceLabel = string.Empty;
            }
            else
            {
                HotkeyModifiers = 0;
                HotkeyVk = 0;
                HotkeyLabel = string.Empty;
                HotkeyDeviceId = string.Empty;
                HotkeyDeviceLabel = string.Empty;
            }
        }
    }

    public sealed class SongCueMemory
    {
        public string FilePath { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public long FileSize { get; set; } = 0;
        public int StartPositionMs { get; set; } = 0;
        public int EndPositionMs { get; set; } = 0;
        public int IntroEndMs { get; set; } = 0;
        public float TrackLufs { get; set; } = 0f;
        public float LoudnessGain { get; set; } = 1.0f;
    }

    public sealed class CustomSfxItem
    {
        public string Name { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
    }

    public sealed class PlayHistoryItem
    {
        public string PlayedAt { get; set; } = string.Empty;
        public int SlotIndex { get; set; } = 0;
        public string DisplayName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public int DurationMs { get; set; } = 0;
    }

    public sealed class AppSettings
    {
        public string MicDeviceId { get; set; } = string.Empty;
        public string OutputDeviceId { get; set; } = string.Empty;
        public string MonitorDeviceId { get; set; } = string.Empty;
        public string LoopbackDeviceId { get; set; } = string.Empty;
        public string LastProcessName { get; set; } = string.Empty;
        public bool ExternalLoopbackEnabled { get; set; } = false;
        public int MusicSourceMode { get; set; } = 0;
        public int MixMode { get; set; } = 1;
        public double MicGain { get; set; } = 1.0;
        public double MusicGain { get; set; } = 1.0;
        public double MasterGain { get; set; } = 1.0;
        public double MonitorGain { get; set; } = 0.8;
        public bool MonitorMicEnabled { get; set; } = false;
        public bool MonitorFollowDuck { get; set; } = true; // 本地监听耳机跟随人声闪避
        public bool DuckingEnabled { get; set; } = true;
        public double DuckingAmount { get; set; } = 0.55;
        public double DuckingHoldSeconds { get; set; } = 1.5; // 说话停顿保持延迟（秒）
        public double DuckingReleaseSeconds { get; set; } = 2.5; // 音乐淡入回弹时长（秒）
        public bool SyncExternalAppMonitorVolume { get; set; } = true; // 本地监听同步控制外部内录软件音量
        public bool NoiseGateEnabled { get; set; } = true;
        public double NoiseGateStrength { get; set; } = 0.55; // 0.0~1.0 动圈防底噪强度（默认 55%）
        public int MicFxPreset { get; set; } = 0; // 0=原声, 1=唱歌混响, 2=KTV回音, 3=磁性电台, 4=喊麦大厅, 5=对讲机
        public double MicFxIntensity { get; set; } = 0.55;
        public bool MusicBoostEnabled { get; set; } = false;
        public bool EqEnabled { get; set; } = false;
        public string EqPresetName { get; set; } = EqPresets.MasterCarName;
        public float EqPreampDb { get; set; } = -2.0f;
        public float EqStereoWidth { get; set; } = 1.35f;
        public float[] EqBandsDb { get; set; } = new float[EqPresets.BandCount];
        public bool HotkeysEnabled { get; set; } = true;
        public bool MinimizeToTray { get; set; } = true;
        public bool AutoCheckUpdates { get; set; } = true;
        public bool AutoSwitchDefaultMic { get; set; } = true;
        public bool DeckLoopEnabled { get; set; } = false;
        public int DeckPlayMode { get; set; } = 0; // 0=单曲停, 1=单曲循环, 2=列表连播
        public bool DeckPlayModeMigrated { get; set; } = false;
        public bool CrossfadeEnabled { get; set; } = true;
        public double CrossfadeSeconds { get; set; } = 2.0;
        public bool LoudnessNormEnabled { get; set; } = true;
        public bool LimiterEnabled { get; set; } = true;
        public double LimiterThresholdDb { get; set; } = -3.0;
        public bool AutoRecordOnStart { get; set; } = false;
        public uint StopHotkeyModifiers { get; set; } = 0;
        public uint StopHotkeyVk { get; set; } = 0x60; // VK_NUMPAD0 (Play/Pause)
        public string StopHotkeyLabel { get; set; } = "Num0";
        public string StopHotkeyDeviceId { get; set; } = string.Empty;
        public string StopHotkeyDeviceLabel { get; set; } = string.Empty;
        public bool PlayPauseHotkeyCleared { get; set; } = false;
        public uint HardStopHotkeyModifiers { get; set; } = 0;
        public uint HardStopHotkeyVk { get; set; } = 0; // 0 = unbound by default
        public string HardStopHotkeyLabel { get; set; } = string.Empty;
        public string HardStopHotkeyDeviceId { get; set; } = string.Empty;
        public string HardStopHotkeyDeviceLabel { get; set; } = string.Empty;
        public uint ModeMicOnlyHotkeyModifiers { get; set; } = 6; // Ctrl+Shift
        public uint ModeMicOnlyHotkeyVk { get; set; } = 0x31;      // 1
        public string ModeMicOnlyHotkeyLabel { get; set; } = "Ctrl+Shift+1";
        public string ModeMicOnlyHotkeyDeviceId { get; set; } = string.Empty;
        public string ModeMicOnlyHotkeyDeviceLabel { get; set; } = string.Empty;
        public bool ModeMicOnlyHotkeyCleared { get; set; } = false;
        public uint ModeMicMusicHotkeyModifiers { get; set; } = 6; // Ctrl+Shift
        public uint ModeMicMusicHotkeyVk { get; set; } = 0x32;      // 2
        public string ModeMicMusicHotkeyLabel { get; set; } = "Ctrl+Shift+2";
        public string ModeMicMusicHotkeyDeviceId { get; set; } = string.Empty;
        public string ModeMicMusicHotkeyDeviceLabel { get; set; } = string.Empty;
        public bool ModeMicMusicHotkeyCleared { get; set; } = false;
        public uint ModeMusicOnlyHotkeyModifiers { get; set; } = 6; // Ctrl+Shift
        public uint ModeMusicOnlyHotkeyVk { get; set; } = 0x33;      // 3
        public string ModeMusicOnlyHotkeyLabel { get; set; } = "Ctrl+Shift+3";
        public string ModeMusicOnlyHotkeyDeviceId { get; set; } = string.Empty;
        public string ModeMusicOnlyHotkeyDeviceLabel { get; set; } = string.Empty;
        public bool ModeMusicOnlyHotkeyCleared { get; set; } = false;
        public uint ModeMasterMuteHotkeyModifiers { get; set; } = 6; // Ctrl+Shift
        public uint ModeMasterMuteHotkeyVk { get; set; } = 0x34;      // 4
        public string ModeMasterMuteHotkeyLabel { get; set; } = "Ctrl+Shift+4";
        public string ModeMasterMuteHotkeyDeviceId { get; set; } = string.Empty;
        public string ModeMasterMuteHotkeyDeviceLabel { get; set; } = string.Empty;
        public bool ModeMasterMuteHotkeyCleared { get; set; } = false;
        public string LockedKeyboardDeviceId { get; set; } = string.Empty;
        public string LockedKeyboardLabel { get; set; } = string.Empty;
        public List<DeviceAliasEntry> KnownInputDevices { get; set; } = new List<DeviceAliasEntry>();
        public string SavedPhysicalMicId { get; set; } = string.Empty;
        public string SavedPhysicalMicName { get; set; } = string.Empty;
        public List<SongSlotConfig> SongSlots { get; set; } = new List<SongSlotConfig>();
        public List<SongCueMemory> SongCueMemories { get; set; } = new List<SongCueMemory>();
        public List<string> BuiltinSfxOverrides { get; set; } = new List<string>();
        public List<CustomSfxItem> CustomSfxItems { get; set; } = new List<CustomSfxItem>();
        public List<PlayHistoryItem> PlayHistory { get; set; } = new List<PlayHistoryItem>();

        // v4.0 广播整点报时与自动节目单配置
        public bool BroadcastAutoEnabled { get; set; } = false;
        public bool BroadcastPreAlertEnabled { get; set; } = true;
        public bool BroadcastPrependPipsToCustom { get; set; } = true; // 兼容保留（当前六声嘀音已固定内置前置）
        public int BroadcastAdvanceSeconds { get; set; } = 6;       // 固定提前 6 秒起播（XX:59:54 → 第6声高嘀准点落 00:00）
        public double BroadcastGapSeconds { get; set; } = 1.8;      // 报完自然留白秒数（0.0~5.0）
        public double BroadcastFadeInSeconds { get; set; } = 2.0;   // 切歌淡入时长秒数（0.5~4.0）
        public string BroadcastBumperPath { get; set; } = string.Empty; // 报后可选电台片花 / 台呼音频路径（留空跳过，随时可换）
        public int BroadcastPlaylistSource { get; set; } = 0;       // 0=从当前歌槽选择, 1=从本地文件夹选歌
        public List<int> BroadcastSlotQueue { get; set; } = new List<int>();
        public string BroadcastFolderPath { get; set; } = string.Empty;
        public bool BroadcastPlaylistLoop { get; set; } = true;
        public bool BroadcastPlaylistShuffle { get; set; } = false;

        public string GetOrAssignInputDeviceTag(string deviceId, bool isMouse)
        {
            return GetOrAssignInputDeviceTag(deviceId, isMouse ? "MOUSE" : "KBD");
        }

        public string GetOrAssignInputDeviceTag(string deviceId, string kind)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) return string.Empty;
            string norm = deviceId.Trim();
            string normKind = string.Equals(kind, "MOUSE", StringComparison.OrdinalIgnoreCase) ? "MOUSE"
                : (string.Equals(kind, "HID", StringComparison.OrdinalIgnoreCase) ? "HID" : "KBD");
            if (KnownInputDevices == null) KnownInputDevices = new List<DeviceAliasEntry>();
            for (int i = 0; i < KnownInputDevices.Count; i++)
            {
                var existing = KnownInputDevices[i];
                if (existing != null && string.Equals(existing.DeviceId, norm, StringComparison.OrdinalIgnoreCase))
                {
                    return FormatDevicePrefix(existing.Kind) + existing.Index;
                }
            }
            int maxIdx = 0;
            for (int i = 0; i < KnownInputDevices.Count; i++)
            {
                var existing = KnownInputDevices[i];
                if (existing != null && string.Equals(existing.Kind, normKind, StringComparison.OrdinalIgnoreCase) && existing.Index > maxIdx)
                {
                    maxIdx = existing.Index;
                }
            }
            var entry = new DeviceAliasEntry
            {
                DeviceId = norm,
                Kind = normKind,
                Index = maxIdx + 1
            };
            KnownInputDevices.Add(entry);
            return FormatDevicePrefix(normKind) + entry.Index;
        }

        private static string FormatDevicePrefix(string kind)
        {
            if (string.Equals(kind, "MOUSE", StringComparison.OrdinalIgnoreCase)) return "鼠";
            if (string.Equals(kind, "HID", StringComparison.OrdinalIgnoreCase)) return "外";
            return "键";
        }

        private const int MaxCueMemories = 1000;
        private const int MaxPlayHistory = 50;

        public void AddPlayHistory(int slotIndex, SongSlotConfig slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.FilePath)) return;
            if (PlayHistory == null) PlayHistory = new List<PlayHistoryItem>();
            PlayHistory.Insert(0, new PlayHistoryItem
            {
                PlayedAt = DateTime.Now.ToString("HH:mm:ss"),
                SlotIndex = slotIndex,
                DisplayName = string.IsNullOrEmpty(slot.DisplayName) ? Path.GetFileNameWithoutExtension(slot.FilePath) : slot.DisplayName,
                FilePath = slot.FilePath,
                DurationMs = slot.DurationMs
            });
            if (PlayHistory.Count > MaxPlayHistory)
            {
                PlayHistory.RemoveRange(MaxPlayHistory, PlayHistory.Count - MaxPlayHistory);
            }
        }

        private static long SafeGetFileSize(string filePath)
        {
            try
            {
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                {
                    return new FileInfo(filePath).Length;
                }
            }
            catch { }
            return 0;
        }

        private SongCueMemory FindCueMemoryEntry(string normPath, string fileName, long size, out int hitIndex)
        {
            hitIndex = -1;
            if (SongCueMemories == null || SongCueMemories.Count == 0) return null;
            for (int i = 0; i < SongCueMemories.Count; i++)
            {
                var e = SongCueMemories[i];
                if (e == null) continue;
                if (string.Equals(e.FilePath, normPath, StringComparison.OrdinalIgnoreCase) &&
                    (e.FileSize == 0 || size == 0 || e.FileSize == size))
                {
                    hitIndex = i;
                    return e;
                }
            }
            if (size > 0)
            {
                for (int i = 0; i < SongCueMemories.Count; i++)
                {
                    var e = SongCueMemories[i];
                    if (e == null) continue;
                    if (e.FileSize == size &&
                        string.Equals(e.FileName, fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        hitIndex = i;
                        return e;
                    }
                }
            }
            return null;
        }

        public bool RememberCuePoint(string filePath, int startPositionMs)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            string normPath = filePath.Trim();
            if (normPath.Length == 0) return false;
            string fileName = Path.GetFileName(normPath);
            long size = SafeGetFileSize(normPath);
            if (SongCueMemories == null) SongCueMemories = new List<SongCueMemory>();

            int hitIndex;
            var entry = FindCueMemoryEntry(normPath, fileName, size, out hitIndex);
            if (entry == null)
            {
                if (startPositionMs <= 0) return false;
                entry = new SongCueMemory
                {
                    FilePath = normPath,
                    FileName = fileName,
                    FileSize = size,
                    StartPositionMs = startPositionMs
                };
                SongCueMemories.Insert(0, entry);
            }
            else
            {
                entry.FilePath = normPath;
                entry.FileName = fileName;
                if (size > 0) entry.FileSize = size;
                entry.StartPositionMs = Math.Max(0, startPositionMs);
                if (entry.StartPositionMs <= 0 && entry.EndPositionMs <= 0 && entry.IntroEndMs <= 0 && Math.Abs(entry.TrackLufs) < 0.01f)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    return true;
                }
                if (hitIndex > 0)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    SongCueMemories.Insert(0, entry);
                }
            }
            if (SongCueMemories.Count > MaxCueMemories)
            {
                SongCueMemories.RemoveRange(MaxCueMemories, SongCueMemories.Count - MaxCueMemories);
            }
            return true;
        }

        public bool RememberTrimEndPoint(string filePath, int endPositionMs)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            string normPath = filePath.Trim();
            if (normPath.Length == 0) return false;
            string fileName = Path.GetFileName(normPath);
            long size = SafeGetFileSize(normPath);
            if (SongCueMemories == null) SongCueMemories = new List<SongCueMemory>();

            int hitIndex;
            var entry = FindCueMemoryEntry(normPath, fileName, size, out hitIndex);
            if (entry == null)
            {
                if (endPositionMs <= 0) return false;
                entry = new SongCueMemory
                {
                    FilePath = normPath,
                    FileName = fileName,
                    FileSize = size,
                    EndPositionMs = endPositionMs
                };
                SongCueMemories.Insert(0, entry);
            }
            else
            {
                entry.FilePath = normPath;
                entry.FileName = fileName;
                if (size > 0) entry.FileSize = size;
                entry.EndPositionMs = Math.Max(0, endPositionMs);
                if (entry.StartPositionMs <= 0 && entry.EndPositionMs <= 0 && entry.IntroEndMs <= 0 && Math.Abs(entry.TrackLufs) < 0.01f)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    return true;
                }
                if (hitIndex > 0)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    SongCueMemories.Insert(0, entry);
                }
            }
            if (SongCueMemories.Count > MaxCueMemories)
            {
                SongCueMemories.RemoveRange(MaxCueMemories, SongCueMemories.Count - MaxCueMemories);
            }
            return true;
        }

        public bool RememberIntroPoint(string filePath, int introEndMs)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            string normPath = filePath.Trim();
            if (normPath.Length == 0) return false;
            string fileName = Path.GetFileName(normPath);
            long size = SafeGetFileSize(normPath);
            if (SongCueMemories == null) SongCueMemories = new List<SongCueMemory>();

            int hitIndex;
            var entry = FindCueMemoryEntry(normPath, fileName, size, out hitIndex);
            if (entry == null)
            {
                if (introEndMs <= 0) return false;
                entry = new SongCueMemory
                {
                    FilePath = normPath,
                    FileName = fileName,
                    FileSize = size,
                    IntroEndMs = introEndMs
                };
                SongCueMemories.Insert(0, entry);
            }
            else
            {
                entry.FilePath = normPath;
                entry.FileName = fileName;
                if (size > 0) entry.FileSize = size;
                entry.IntroEndMs = Math.Max(0, introEndMs);
                if (entry.StartPositionMs <= 0 && entry.EndPositionMs <= 0 && entry.IntroEndMs <= 0 && Math.Abs(entry.TrackLufs) < 0.01f)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    return true;
                }
                if (hitIndex > 0)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    SongCueMemories.Insert(0, entry);
                }
            }
            if (SongCueMemories.Count > MaxCueMemories)
            {
                SongCueMemories.RemoveRange(MaxCueMemories, SongCueMemories.Count - MaxCueMemories);
            }
            return true;
        }

        public bool RememberLoudness(string filePath, float lufs, float gainLinear)
        {
            if (string.IsNullOrEmpty(filePath)) return false;
            string normPath = filePath.Trim();
            if (normPath.Length == 0) return false;
            string fileName = Path.GetFileName(normPath);
            long size = SafeGetFileSize(normPath);
            if (SongCueMemories == null) SongCueMemories = new List<SongCueMemory>();

            int hitIndex;
            var entry = FindCueMemoryEntry(normPath, fileName, size, out hitIndex);
            if (entry == null)
            {
                entry = new SongCueMemory
                {
                    FilePath = normPath,
                    FileName = fileName,
                    FileSize = size,
                    TrackLufs = lufs,
                    LoudnessGain = gainLinear
                };
                SongCueMemories.Insert(0, entry);
            }
            else
            {
                entry.FilePath = normPath;
                entry.FileName = fileName;
                if (size > 0) entry.FileSize = size;
                entry.TrackLufs = lufs;
                entry.LoudnessGain = gainLinear;
                if (hitIndex > 0)
                {
                    SongCueMemories.RemoveAt(hitIndex);
                    SongCueMemories.Insert(0, entry);
                }
            }
            if (SongCueMemories.Count > MaxCueMemories)
            {
                SongCueMemories.RemoveRange(MaxCueMemories, SongCueMemories.Count - MaxCueMemories);
            }
            return true;
        }

        public int RecallCuePoint(string filePath, int durationMs)
        {
            if (string.IsNullOrEmpty(filePath)) return 0;
            string normPath = filePath.Trim();
            string fileName = Path.GetFileName(normPath);
            long size = SafeGetFileSize(normPath);
            int hitIndex;
            var entry = FindCueMemoryEntry(normPath, fileName, size, out hitIndex);
            if (entry == null || entry.StartPositionMs <= 0) return 0;
            if (durationMs > 1000 && entry.StartPositionMs >= durationMs - 500) return 0;
            entry.FilePath = normPath;
            entry.FileName = fileName;
            if (size > 0) entry.FileSize = size;
            return entry.StartPositionMs;
        }

        public void RecallTrackMeta(SongSlotConfig slot)
        {
            if (slot == null || string.IsNullOrEmpty(slot.FilePath)) return;
            string normPath = slot.FilePath.Trim();
            string fileName = Path.GetFileName(normPath);
            long size = SafeGetFileSize(normPath);
            int hitIndex;
            var entry = FindCueMemoryEntry(normPath, fileName, size, out hitIndex);
            if (entry == null) return;
            if (entry.IntroEndMs > 0 && (slot.DurationMs <= 1000 || entry.IntroEndMs < slot.DurationMs - 200))
            {
                slot.IntroEndMs = entry.IntroEndMs;
            }
            if (entry.EndPositionMs > slot.StartPositionMs + 500 && (slot.DurationMs <= 1000 || entry.EndPositionMs < slot.DurationMs - 50))
            {
                slot.EndPositionMs = entry.EndPositionMs;
            }
            if (Math.Abs(entry.TrackLufs) > 0.01f && entry.LoudnessGain > 0.1f)
            {
                slot.TrackLufs = entry.TrackLufs;
                slot.LoudnessGain = entry.LoudnessGain;
                slot.LoudnessFileSize = size;
            }
        }

        public bool SeedCueMemoriesFromCurrentSlots()
        {
            if (SongSlots == null || SongSlots.Count == 0) return false;
            if (SongCueMemories == null) SongCueMemories = new List<SongCueMemory>();
            bool changed = false;
            for (int i = 0; i < SongSlots.Count; i++)
            {
                var slot = SongSlots[i];
                if (slot == null || string.IsNullOrEmpty(slot.FilePath) || slot.StartPositionMs <= 0) continue;
                string normPath = slot.FilePath.Trim();
                long size = SafeGetFileSize(normPath);
                bool existsExact = SongCueMemories.Any(e =>
                    e != null &&
                    string.Equals(e.FilePath, normPath, StringComparison.OrdinalIgnoreCase) &&
                    (e.FileSize == size || size == 0) &&
                    e.StartPositionMs == slot.StartPositionMs);
                if (!existsExact)
                {
                    if (RememberCuePoint(normPath, slot.StartPositionMs))
                    {
                        changed = true;
                    }
                }
            }
            return changed;
        }

        private static string GetConfigPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "LiveDeck", "config.xml");
        }

        public static AppSettings Load()
        {
            return LoadFromPath(GetConfigPath());
        }

        private static AppSettings TryDeserializeFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var fi = new FileInfo(path);
                if (fi.Length == 0) return null;
                var ser = new XmlSerializer(typeof(AppSettings));
                using (var fs = File.OpenRead(path))
                {
                    return ser.Deserialize(fs) as AppSettings;
                }
            }
            catch
            {
                return null;
            }
        }

        internal static AppSettings LoadFromPath(string path)
        {
            AppSettings s = TryDeserializeFile(path);
            if (s == null)
            {
                // Auto-recover from atomic backup if main config was corrupted (e.g. sudden power loss)
                s = TryDeserializeFile(path + ".bak");
            }
            if (s == null) s = new AppSettings();
            if (s.SongSlots == null) s.SongSlots = new List<SongSlotConfig>();
            if (s.SongCueMemories == null) s.SongCueMemories = new List<SongCueMemory>();
            if (s.BuiltinSfxOverrides == null) s.BuiltinSfxOverrides = new List<string>();
            while (s.BuiltinSfxOverrides.Count < 5) s.BuiltinSfxOverrides.Add(string.Empty);
            if (s.CustomSfxItems == null) s.CustomSfxItems = new List<CustomSfxItem>();
            if (s.PlayHistory == null) s.PlayHistory = new List<PlayHistoryItem>();
            if (s.SongSlots.Count == 0)
            {
                for (int i = 0; i < 5; i++)
                {
                    var slot = new SongSlotConfig();
                    slot.AssignDefaultNumpadKey(i);
                    s.SongSlots.Add(slot);
                }
            }
            else if (s.SongSlots.All(sl => sl.HotkeyVk == 0 && string.IsNullOrEmpty(sl.HotkeyLabel)))
            {
                // Migrate older configs to Numpad 1..9 defaults
                for (int i = 0; i < s.SongSlots.Count; i++)
                {
                    s.SongSlots[i].AssignDefaultNumpadKey(i);
                }
            }
            if (!s.PlayPauseHotkeyCleared && s.StopHotkeyVk == 0 && string.IsNullOrEmpty(s.StopHotkeyLabel))
            {
                s.StopHotkeyModifiers = 0;
                s.StopHotkeyVk = 0x60;
                s.StopHotkeyLabel = "Num0";
            }
            if (!s.ModeMicOnlyHotkeyCleared && s.ModeMicOnlyHotkeyVk == 0 && string.IsNullOrEmpty(s.ModeMicOnlyHotkeyLabel))
            {
                s.ModeMicOnlyHotkeyModifiers = 6;
                s.ModeMicOnlyHotkeyVk = 0x31;
                s.ModeMicOnlyHotkeyLabel = "Ctrl+Shift+1";
            }
            if (!s.ModeMicMusicHotkeyCleared && s.ModeMicMusicHotkeyVk == 0 && string.IsNullOrEmpty(s.ModeMicMusicHotkeyLabel))
            {
                s.ModeMicMusicHotkeyModifiers = 6;
                s.ModeMicMusicHotkeyVk = 0x32;
                s.ModeMicMusicHotkeyLabel = "Ctrl+Shift+2";
            }
            if (!s.ModeMusicOnlyHotkeyCleared && s.ModeMusicOnlyHotkeyVk == 0 && string.IsNullOrEmpty(s.ModeMusicOnlyHotkeyLabel))
            {
                s.ModeMusicOnlyHotkeyModifiers = 6;
                s.ModeMusicOnlyHotkeyVk = 0x33;
                s.ModeMusicOnlyHotkeyLabel = "Ctrl+Shift+3";
            }
            if (!s.ModeMasterMuteHotkeyCleared && s.ModeMasterMuteHotkeyVk == 0 && string.IsNullOrEmpty(s.ModeMasterMuteHotkeyLabel))
            {
                s.ModeMasterMuteHotkeyModifiers = 6;
                s.ModeMasterMuteHotkeyVk = 0x34;
                s.ModeMasterMuteHotkeyLabel = "Ctrl+Shift+4";
            }
            if (double.IsNaN(s.MicGain) || double.IsInfinity(s.MicGain) || s.MicGain < 0.0 || s.MicGain > 2.5) s.MicGain = 1.0;
            if (double.IsNaN(s.MusicGain) || double.IsInfinity(s.MusicGain) || s.MusicGain < 0.0 || s.MusicGain > 5.0) s.MusicGain = 1.0;
            if (double.IsNaN(s.MonitorGain) || double.IsInfinity(s.MonitorGain) || s.MonitorGain < 0.0 || s.MonitorGain > 1.5) s.MonitorGain = 0.8;
            if (double.IsNaN(s.DuckingAmount) || double.IsInfinity(s.DuckingAmount) || s.DuckingAmount < 0.0 || s.DuckingAmount > 1.0) s.DuckingAmount = 0.55;
            if (double.IsNaN(s.MasterGain) || double.IsInfinity(s.MasterGain) || s.MasterGain < 0.0 || s.MasterGain > 1.5) s.MasterGain = 1.0;
            if (s.EqBandsDb == null || s.EqBandsDb.Length != EqPresets.BandCount ||
                (string.Equals(s.EqPresetName, EqPresets.MasterCarName, StringComparison.Ordinal) && s.EqBandsDb.All(v => Math.Abs(v) < 0.001f)))
            {
                var master = EqPresets.GetDefaultMasterPreset();
                s.EqPresetName = master.Name;
                s.EqBandsDb = EqPresets.CloneBands(master.BandsDb);
                s.EqPreampDb = master.PreampDb;
                s.EqStereoWidth = master.StereoWidth;
            }
            else
            {
                for (int i = 0; i < s.EqBandsDb.Length; i++)
                {
                    if (float.IsNaN(s.EqBandsDb[i]) || float.IsInfinity(s.EqBandsDb[i]) || s.EqBandsDb[i] < -24.0f || s.EqBandsDb[i] > 24.0f)
                        s.EqBandsDb[i] = 0.0f;
                }
            }
            if (float.IsNaN(s.EqPreampDb) || float.IsInfinity(s.EqPreampDb) || s.EqPreampDb < -24.0f || s.EqPreampDb > 24.0f) s.EqPreampDb = -2.0f;
            if (float.IsNaN(s.EqStereoWidth) || float.IsInfinity(s.EqStereoWidth) || s.EqStereoWidth < 0.0f || s.EqStereoWidth > 2.0f) s.EqStereoWidth = 1.35f;
            if (s.DuckingHoldSeconds <= 0.05) s.DuckingHoldSeconds = 1.5;
            if (s.DuckingReleaseSeconds <= 0.1) s.DuckingReleaseSeconds = 2.5;
            if (double.IsNaN(s.NoiseGateStrength) || s.NoiseGateStrength < 0.0 || s.NoiseGateStrength > 1.0) s.NoiseGateStrength = 0.55;
            if (!s.DeckPlayModeMigrated)
            {
                if (s.DeckLoopEnabled) s.DeckPlayMode = 1;
                s.DeckPlayModeMigrated = true;
            }
            if (s.DeckPlayMode < 0 || s.DeckPlayMode > 2) s.DeckPlayMode = 0;
            if (double.IsNaN(s.CrossfadeSeconds) || s.CrossfadeSeconds < 1.0 || s.CrossfadeSeconds > 4.0) s.CrossfadeSeconds = 2.0;
            if (double.IsNaN(s.LimiterThresholdDb) || s.LimiterThresholdDb < -12.0 || s.LimiterThresholdDb > -0.1) s.LimiterThresholdDb = -3.0;
            if (s.BroadcastAdvanceSeconds < 0 || s.BroadcastAdvanceSeconds > 15) s.BroadcastAdvanceSeconds = 5;
            if (double.IsNaN(s.BroadcastGapSeconds) || s.BroadcastGapSeconds < 0.0 || s.BroadcastGapSeconds > 5.0) s.BroadcastGapSeconds = 1.8;
            if (double.IsNaN(s.BroadcastFadeInSeconds) || s.BroadcastFadeInSeconds < 0.5 || s.BroadcastFadeInSeconds > 4.0) s.BroadcastFadeInSeconds = 2.0;
            if (s.BroadcastPlaylistSource < 0 || s.BroadcastPlaylistSource > 1) s.BroadcastPlaylistSource = 0;
            if (s.BroadcastSlotQueue == null) s.BroadcastSlotQueue = new List<int>();
            if (s.BroadcastFolderPath == null) s.BroadcastFolderPath = string.Empty;
            s.MusicBoostEnabled = false;
            return s;
        }

        public void Save()
        {
            SaveToPath(GetConfigPath());
        }

        internal void SaveToPath(string path)
        {
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                string tmpPath = path + ".tmp";
                string bakPath = path + ".bak";
                var ser = new XmlSerializer(typeof(AppSettings));
                using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    ser.Serialize(fs, this);
                    fs.Flush(true);
                }
                if (new FileInfo(tmpPath).Length <= 0)
                {
                    try { File.Delete(tmpPath); } catch { }
                    return;
                }
                if (File.Exists(path) && new FileInfo(path).Length > 0)
                {
                    try
                    {
                        File.Replace(tmpPath, path, bakPath, ignoreMetadataErrors: true);
                    }
                    catch
                    {
                        File.Copy(path, bakPath, true);
                        File.Delete(path);
                        File.Move(tmpPath, path);
                    }
                }
                else
                {
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(tmpPath, path);
                }
            }
            catch { }
        }
    }
}
