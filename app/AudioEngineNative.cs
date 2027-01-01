using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace LiveDeck
{
    public enum MusicSourceMode
    {
        ProcessInclude = 0,
        ProcessExclude = 1,
        DeviceLoopback = 2,
        None = 3
    }

    public enum MixMode
    {
        MicOnly = 0,
        MicAndMusic = 1,
        MusicOnly = 2
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NativeDeviceInfo
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Id;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string Name;

        public int IsDefault;
        public int IsVirtualCable;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NativeProcessInfo
    {
        public uint Pid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string ProcessName;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string DisplayTitle;

        public int IsPlayingAudio;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NativeStartConfig
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string MicDeviceId;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string OutputDeviceId;

        public int MusicSourceMode;
        public uint TargetPid;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string LoopbackDeviceId;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string MonitorDeviceId;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct NativeRuntimeStatus
    {
        public int IsRunning;
        public int SampleRate;
        public int Channels;
        public int ProcessLoopbackSupported;
        public int IsDuckingActive;
        public float MicLevel;
        public float MusicLevel;
        public float OutputLevel;
        public uint MicPackets;
        public uint MusicPackets;
        public uint RenderCallbacks;
        public int LastMusicErrorHr;
        public int DeckIsPlaying;
        public int DeckIsPaused;
        public int DeckActiveSlot;
        public int DeckPositionMs;
        public int DeckDurationMs;
        public float DeckLevel;
        public float CurrentDuckGain;
        public int DeckDuckAutoPaused;
        public int PflIsPlaying;
        public int PflActiveSlot;
        public int PflPositionMs;
        public int DeckIsFadingOut;
        public int RecIsRecording;
        public int RecElapsedMs;
    }

    public sealed class DeviceItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsDefault { get; set; }
        public bool IsVirtualCable { get; set; }

        public string ShortName
        {
            get
            {
                if (string.IsNullOrEmpty(Name)) return string.Empty;
                if (Name.Contains("CABLE Input")) return "CABLE Input";
                if (Name.Contains("CABLE In 16ch")) return "CABLE In 16ch";
                if (Name.Contains("CABLE Output")) return "CABLE Output";
                return Name.Trim();
            }
        }

        public string DisplayText
        {
            get
            {
                if (string.IsNullOrEmpty(Id)) return Name;
                if (IsVirtualCable) return Name + " · 虚拟声卡";
                if (IsDefault) return Name + " · 系统默认";
                return Name;
            }
        }
    }

    public sealed class ProcessItem
    {
        public uint Pid { get; set; }
        public string ProcessName { get; set; }
        public string FriendlyName { get; set; }
        public string DisplayTitle { get; set; }
        public bool IsPlayingAudio { get; set; }
        public bool IsKnownMusic { get; set; }

        public string DisplayText
        {
            get { return ProcessDisplayHelper.FormatDisplayText(this); }
        }
    }

    public static class AudioEngineNative
    {
        private const string DllName = "AudioEngine.dll";

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_ProbeProcessLoopback(out int outHResult);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_EnumDevices(int dataFlow, [Out] NativeDeviceInfo[] buffer, int maxCount);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_EnumAudioProcesses([Out] NativeProcessInfo[] buffer, int maxCount);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_Start(ref NativeStartConfig cfg, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_UpdateMusicSource(int musicSourceMode, uint targetPid, string loopbackDeviceId, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_Stop();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMixParams(int mixMode, float micGain, float musicGain, int duckingEnabled, float duckingAmount, float duckingThreshold);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetDuckingTiming(int holdMs, int releaseMs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_SetProcessTreeVolume(uint rootPid, float volumeScalar);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_RestoreProcessTreeVolumes();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetExternalCompGain(float compGain);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetDspOptions(int noiseGateEnabled, int musicBoostEnabled);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetNoiseGateStrength(float strength);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetLimiterParams(int enabled, float thresholdDb);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetEqParams(int enabled, [In] float[] bandGainsDb20, float preampDb, float stereoWidth);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMicFx(int preset, float intensity);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMicMute(int muted);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_GetMicMute();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMasterGain(float masterGain);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMasterMute(int muted);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_GetMasterMute();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetLoopbackToAir(int onAir);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_GetLoopbackToAir();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMonitorParams(float monitorGain, int monitorMicEnabled);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SetMonitorFollowDuck(int followDuck);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int MMM_UpdateMonitorDevice(string monitorDeviceId);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int MMM_EnsureDeviceMaxVolume(string deviceId);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_GetStatus(out NativeRuntimeStatus outStatus);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_GetDefaultDeviceId(int dataFlow, StringBuilder outId, int outIdChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_SetDefaultDevice(string deviceId);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_SetEndpointVisibility(string deviceId, int visible);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_DeckPlayFile(int slotIndex, string filePath, int startPositionMs, int loop, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_DeckPlayFileEx(int slotIndex, string filePath, int startPositionMs, int loop, float trackGain, int crossfadeMs, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_DeckPlayFileTrim(int slotIndex, string filePath, int startPositionMs, int endPositionMs, int loop, float trackGain, int crossfadeMs, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckSetTrimRange(int startPositionMs, int endPositionMs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckSetTrackGain(float trackGain);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_DeckFadeOutStop(int fadeMs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int MMM_AnalyzeTrackLoudness(string filePath, out float outLufs, out float outGainLinear, out float outPeak);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_RecStart(string filePath, int bitrateBps, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_RecStop();

        public static bool DeckPlayFileEx(int slotIndex, string filePath, int startPositionMs, bool loop, float trackGain, int crossfadeMs, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_DeckPlayFileEx(slotIndex, filePath, Math.Max(0, startPositionMs), loop ? 1 : 0, trackGain, Math.Max(0, crossfadeMs), sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        public static bool DeckPlayFileTrim(int slotIndex, string filePath, int startPositionMs, int endPositionMs, bool loop, float trackGain, int crossfadeMs, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_DeckPlayFileTrim(slotIndex, filePath, Math.Max(0, startPositionMs), Math.Max(0, endPositionMs), loop ? 1 : 0, trackGain, Math.Max(0, crossfadeMs), sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        public static bool DeckPlayFileTrimFadeIn(int slotIndex, string filePath, int startPositionMs, int endPositionMs, bool loop, float trackGain, int fadeInMs, out string error)
        {
            var sb = new StringBuilder(512);
            int encFade = fadeInMs >= 100 ? -Math.Min(6000, fadeInMs) : 0;
            int ok = MMM_DeckPlayFileTrim(slotIndex, filePath, Math.Max(0, startPositionMs), Math.Max(0, endPositionMs), loop ? 1 : 0, trackGain, encFade, sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        public static bool AnalyzeTrackLoudness(string filePath, out float lufs, out float gainLinear, out float peak)
        {
            lufs = -14.0f;
            gainLinear = 1.0f;
            peak = 0.0f;
            if (string.IsNullOrEmpty(filePath)) return false;
            return MMM_AnalyzeTrackLoudness(filePath, out lufs, out gainLinear, out peak) != 0;
        }

        public static bool RecStart(string filePath, int bitrateBps, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_RecStart(filePath, bitrateBps, sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_DeckSeek(int positionMs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckStop();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckRemapAfterSlotRemoved(int removedSlotIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckSetPaused(int paused);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_DeckSetLoop(int loop);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_PflPlayFile(int slotIndex, string filePath, int startPositionMs, string monitorDeviceId, float gain, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_PflSeek(int positionMs);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_PflStop();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_SfxPlayFile(int tagId, string filePath, float gain, StringBuilder errBuf, int errBufChars);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern int MMM_SfxGetActiveTag();

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_SfxStopAll();

        // Returns: 1 = started playing, 2 = toggled OFF (stopped same tagId), 0 = error
        public static int SfxPlayFile(int tagId, string filePath, float gain, out string error)
        {
            var sb = new StringBuilder(512);
            int res = MMM_SfxPlayFile(tagId, filePath, gain, sb, sb.Capacity);
            error = res != 0 ? null : sb.ToString();
            return res;
        }

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_PflSetGain(float gain);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_PflRemapAfterSlotRemoved(int removedSlotIndex);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
        public static extern void MMM_PflRemapAfterSlotMoved(int fromSlotIndex, int toSlotIndex);

        public static bool PflPlayFile(int slotIndex, string filePath, int startPositionMs, string monitorDeviceId, float gain, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_PflPlayFile(slotIndex, filePath, Math.Max(0, startPositionMs), monitorDeviceId ?? string.Empty, gain, sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        public static extern int MMM_ProbeAudioDurationMs(string filePath);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
        private static extern int MMM_ExtractWaveformPeaks(string filePath, [Out] float[] outPeaks, int peakCount, out int outDurationMs);

        public static List<DeviceItem> EnumDevices(bool capture)
        {
            const int max = 64;
            var raw = new NativeDeviceInfo[max];
            int count = MMM_EnumDevices(capture ? 1 : 0, raw, max);
            var list = new List<DeviceItem>(Math.Max(0, count));
            for (int i = 0; i < count && i < max; i++)
            {
                list.Add(new DeviceItem
                {
                    Id = raw[i].Id ?? string.Empty,
                    Name = raw[i].Name ?? string.Empty,
                    IsDefault = raw[i].IsDefault != 0,
                    IsVirtualCable = raw[i].IsVirtualCable != 0
                });
            }
            return list;
        }

        public static List<ProcessItem> EnumProcesses()
        {
            const int max = 128;
            var raw = new NativeProcessInfo[max];
            int count = MMM_EnumAudioProcesses(raw, max);
            var list = new List<ProcessItem>(Math.Max(0, count));
            for (int i = 0; i < count && i < max; i++)
            {
                string exe = raw[i].ProcessName ?? string.Empty;
                list.Add(new ProcessItem
                {
                    Pid = raw[i].Pid,
                    ProcessName = exe,
                    FriendlyName = ProcessDisplayHelper.GetFriendlyAppName(raw[i].Pid, exe),
                    DisplayTitle = raw[i].DisplayTitle ?? string.Empty,
                    IsPlayingAudio = raw[i].IsPlayingAudio != 0,
                    IsKnownMusic = ProcessDisplayHelper.IsKnownMusicApp(exe)
                });
            }
            return list;
        }

        public static string GetDefaultDeviceId(bool capture)
        {
            var sb = new StringBuilder(256);
            return MMM_GetDefaultDeviceId(capture ? 1 : 0, sb, sb.Capacity) != 0 ? sb.ToString() : string.Empty;
        }

        public static bool SetDefaultDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return false;
            return MMM_SetDefaultDevice(deviceId) != 0;
        }

        public static bool SetEndpointVisibility(string deviceId, bool visible)
        {
            if (string.IsNullOrEmpty(deviceId)) return false;
            return MMM_SetEndpointVisibility(deviceId, visible ? 1 : 0) != 0;
        }

        public static int HideUnusedVbCable16ch()
        {
            int hiddenCount = 0;
            var render = EnumDevices(false);
            var unused16ch = new List<DeviceItem>();
            for (int i = 0; i < render.Count; i++)
            {
                var d = render[i];
                if (d.IsVirtualCable && d.Name.IndexOf("16ch", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    unused16ch.Add(d);
                }
            }
            if (unused16ch.Count == 0) return 0;

            bool anyDefault = false;
            for (int i = 0; i < unused16ch.Count; i++)
            {
                if (unused16ch[i].IsDefault) { anyDefault = true; break; }
            }
            if (anyDefault)
            {
                DeviceItem physical = null;
                for (int i = 0; i < render.Count; i++)
                {
                    if (!render[i].IsVirtualCable) { physical = render[i]; break; }
                }
                if (physical != null) SetDefaultDevice(physical.Id);
            }

            for (int i = 0; i < unused16ch.Count; i++)
            {
                if (SetEndpointVisibility(unused16ch[i].Id, false))
                {
                    hiddenCount++;
                }
            }
            return hiddenCount;
        }

        public static bool Start(NativeStartConfig cfg, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_Start(ref cfg, sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        public static bool UpdateMusicSource(MusicSourceMode mode, uint targetPid, string loopbackDeviceId, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_UpdateMusicSource((int)mode, targetPid, loopbackDeviceId ?? string.Empty, sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        public static bool DeckPlayFile(int slotIndex, string filePath, int startPositionMs, bool loop, out string error)
        {
            var sb = new StringBuilder(512);
            int ok = MMM_DeckPlayFile(slotIndex, filePath, Math.Max(0, startPositionMs), loop ? 1 : 0, sb, sb.Capacity);
            error = ok != 0 ? null : sb.ToString();
            return ok != 0;
        }

        public static byte[] ExtractWaveformPeaks(string filePath, int peakCount, out int durationMs)
        {
            durationMs = 0;
            if (string.IsNullOrEmpty(filePath) || peakCount <= 0) return null;
            if (peakCount < 16) peakCount = 16;
            if (peakCount > 512) peakCount = 512;

            var floats = new float[peakCount];
            int got = MMM_ExtractWaveformPeaks(filePath, floats, peakCount, out durationMs);
            if (got <= 0) return null;

            var bytes = new byte[got];
            for (int i = 0; i < got; i++)
            {
                float v = floats[i];
                if (v < 0f) v = 0f;
                if (v > 1f) v = 1f;
                bytes[i] = (byte)Math.Round(v * 255.0);
            }
            return bytes;
        }
    }
}
