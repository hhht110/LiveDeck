using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;

namespace LiveDeck
{
    public static class TimeSignalGenerator
    {
        public const int FixedPipsAdvanceSeconds = 6; // XX:59:54 起播（0.95s 前导静音 → 5低嘀 59:55~59:59 → 第6声高嘀准点落 00:00）
        public const int FixedPipsExpectedBytes = 169394;
        private const string EmbeddedSixPipsResource = "LiveDeck.Assets.radio_time_signal_6pips.mp3";
        private const string EmbeddedDefaultVoicesZipResource = "LiveDeck.Assets.default_hour_voices.zip";
        private const string DefaultVoicesCacheSubdir = "default_voices_v2";
        private const int TargetSampleRate = 48000;
        private static readonly string[] SupportedExts = { ".mp3", ".wav", ".flac", ".m4a", ".aac", ".wma", ".ogg", ".mp4" };
        private static readonly string[] CustomTimeSignalExts = { ".mp3", ".wav", ".m4a", ".flac" };
        private static readonly object GenLock = new object();

        public static string GetTimeSignalsDirectory()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(baseDir, "TimeSignals");
        }

        public static string EnsureTimeSignalsDirectory()
        {
            string dir = GetTimeSignalsDirectory();
            try
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            }
            catch { }
            return dir;
        }

        public static string FindCustomTimeSignalFile(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            string dir = GetTimeSignalsDirectory();
            if (!Directory.Exists(dir)) return null;

            string h2 = hour.ToString("00");
            string h1 = hour.ToString();
            for (int i = 0; i < CustomTimeSignalExts.Length; i++)
            {
                string ext = CustomTimeSignalExts[i];
                string p2 = Path.Combine(dir, h2 + ext);
                if (File.Exists(p2)) return p2;
                if (h1 != h2)
                {
                    string p1 = Path.Combine(dir, h1 + ext);
                    if (File.Exists(p1)) return p1;
                }
            }
            return null;
        }

        public static int CountReadyCustomFiles(out bool[] perHourReady)
        {
            perHourReady = new bool[24];
            int count = 0;
            for (int h = 0; h < 24; h++)
            {
                bool ready = !string.IsNullOrEmpty(FindCustomTimeSignalFile(h));
                perHourReady[h] = ready;
                if (ready) count++;
            }
            return count;
        }

        public static string GetFixedSixPipsCachePath()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string cacheDir = Path.Combine(local, "LiveDeck", "timesignal_cache");
            if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
            return Path.Combine(cacheDir, "builtin_radio_6pips_v1.mp3");
        }

        public static string EnsureFixedSixPipsPath()
        {
            lock (GenLock)
            {
                string outPath = GetFixedSixPipsCachePath();
                try
                {
                    if (File.Exists(outPath) && new FileInfo(outPath).Length == FixedPipsExpectedBytes)
                    {
                        return outPath;
                    }
                }
                catch { }

                var asm = typeof(TimeSignalGenerator).Assembly;
                using (var stream = asm.GetManifestResourceStream(EmbeddedSixPipsResource))
                {
                    if (stream == null)
                    {
                        throw new FileNotFoundException("未找到内置六声报时音频资源：" + EmbeddedSixPipsResource);
                    }
                    string tmpPath = outPath + ".tmp";
                    using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        stream.CopyTo(fs);
                        fs.Flush(true);
                    }
                    if (File.Exists(outPath))
                    {
                        try { File.Delete(outPath); } catch { }
                    }
                    File.Move(tmpPath, outPath);
                }
                return outPath;
            }
        }

        public static string GetDefaultVoicesCacheDirectory()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string cacheDir = Path.Combine(local, "LiveDeck", "timesignal_cache", DefaultVoicesCacheSubdir);
            if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
            return cacheDir;
        }

        public static void EnsureAllDefaultHourVoicesExtracted()
        {
            lock (GenLock)
            {
                string cacheDir = GetDefaultVoicesCacheDirectory();
                var asm = typeof(TimeSignalGenerator).Assembly;
                using (var stream = asm.GetManifestResourceStream(EmbeddedDefaultVoicesZipResource))
                {
                    if (stream == null) return;
                    using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false))
                    {
                        foreach (var entry in archive.Entries)
                        {
                            if (string.IsNullOrEmpty(entry.Name) || !entry.Name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
                                continue;
                            string outPath = Path.Combine(cacheDir, entry.Name);
                            try
                            {
                                if (File.Exists(outPath) && new FileInfo(outPath).Length == entry.Length && entry.Length > 8192)
                                    continue;
                            }
                            catch { }

                            string tmpPath = outPath + ".tmp";
                            using (var src = entry.Open())
                            using (var fs = new FileStream(tmpPath, FileMode.Create, FileAccess.Write, FileShare.None))
                            {
                                src.CopyTo(fs);
                                fs.Flush(true);
                            }
                            if (File.Exists(outPath))
                            {
                                try { File.Delete(outPath); } catch { }
                            }
                            File.Move(tmpPath, outPath);
                        }
                    }
                }
                // Best-effort cleanup of superseded v1 cache folder
                try
                {
                    string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string oldDir = Path.Combine(local, "LiveDeck", "timesignal_cache", "default_voices_v1");
                    if (Directory.Exists(oldDir)) Directory.Delete(oldDir, recursive: true);
                }
                catch { }
            }
        }

        public static string EnsureDefaultHourVoicePath(int hour)
        {
            int idx = (hour == 24) ? 24 : (((hour % 24) + 24) % 24);
            string fileName = idx.ToString("00") + ".mp3";
            try
            {
                string cacheDir = GetDefaultVoicesCacheDirectory();
                string outPath = Path.Combine(cacheDir, fileName);
                if (!File.Exists(outPath) || new FileInfo(outPath).Length < 8192)
                {
                    EnsureAllDefaultHourVoicesExtracted();
                }
                if (File.Exists(outPath) && new FileInfo(outPath).Length >= 8192)
                {
                    return outPath;
                }
            }
            catch { }
            return string.Empty;
        }

        public static string ResolveHourVoicePath(int hour, out bool isCustomOverride)
        {
            hour = ((hour % 24) + 24) % 24;
            string custom = FindCustomTimeSignalFile(hour);
            if (!string.IsNullOrEmpty(custom))
            {
                isCustomOverride = true;
                return custom;
            }
            isCustomOverride = false;
            return EnsureDefaultHourVoicePath(hour);
        }

        public static bool InstallBuiltInMidnight24Override()
        {
            try
            {
                string src24 = EnsureDefaultHourVoicePath(24);
                if (string.IsNullOrEmpty(src24) || !File.Exists(src24)) return false;

                string dir = EnsureTimeSignalsDirectory();
                for (int i = 0; i < CustomTimeSignalExts.Length; i++)
                {
                    string ext = CustomTimeSignalExts[i];
                    string p00 = Path.Combine(dir, "00" + ext);
                    if (File.Exists(p00)) File.Delete(p00);
                    string p0 = Path.Combine(dir, "0" + ext);
                    if (File.Exists(p0)) File.Delete(p0);
                }
                string dst = Path.Combine(dir, "00.mp3");
                File.Copy(src24, dst, overwrite: true);
                return File.Exists(dst);
            }
            catch
            {
                return false;
            }
        }

        public static string GetBuiltinVoiceCachePath(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string cacheDir = Path.Combine(local, "LiveDeck", "timesignal_cache");
            if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
            return Path.Combine(cacheDir, string.Format("builtin_voice_{0:00}_v1.wav", hour));
        }

        public static string EnsureBuiltinVoiceOnlyPath(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            lock (GenLock)
            {
                string wavPath = GetBuiltinVoiceCachePath(hour);
                try
                {
                    if (File.Exists(wavPath) && new FileInfo(wavPath).Length > 20000)
                    {
                        return wavPath;
                    }
                }
                catch { }

                float[] ttsMono48k = TrySynthesizeChineseHourAnnouncement(hour);
                if (ttsMono48k == null || ttsMono48k.Length == 0)
                {
                    return string.Empty;
                }

                // Short clean head/tail safety pad so it connects seamlessly after the fixed 6-pip MP3
                int padHead = (int)(0.05 * TargetSampleRate);
                int padTail = (int)(0.18 * TargetSampleRate);
                int total = padHead + ttsMono48k.Length + padTail;
                float[] outBuf = new float[total];
                float maxAbs = 0f;
                for (int i = 0; i < ttsMono48k.Length; i++)
                {
                    float a = Math.Abs(ttsMono48k[i]);
                    if (a > maxAbs) maxAbs = a;
                }
                float gain = maxAbs > 0.01f ? Math.Min(2.4f, 0.80f / maxAbs) : 1.0f;
                for (int i = 0; i < ttsMono48k.Length; i++)
                {
                    float v = ttsMono48k[i] * gain;
                    if (v > 0.92f) v = 0.92f;
                    else if (v < -0.92f) v = -0.92f;
                    outBuf[padHead + i] = v;
                }

                SaveStereoWavAtomic(wavPath, outBuf, outBuf);
                return wavPath;
            }
        }

        public static string GetBuiltinCachePath(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string cacheDir = Path.Combine(local, "LiveDeck", "timesignal_cache");
            if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
            return Path.Combine(cacheDir, string.Format("builtin_ts_{0:00}_v2.wav", hour));
        }

        public static string GetBuiltinPipsOnlyPath()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string cacheDir = Path.Combine(local, "LiveDeck", "timesignal_cache");
            if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir);
            return Path.Combine(cacheDir, "builtin_pips_v2.wav");
        }

        public static string EnsureBuiltinPipsOnlyPath()
        {
            lock (GenLock)
            {
                string wavPath = GetBuiltinPipsOnlyPath();
                try
                {
                    if (File.Exists(wavPath) && new FileInfo(wavPath).Length > 100000)
                    {
                        return wavPath;
                    }
                }
                catch { }

                GenerateBuiltinPipsOnlyWav(wavPath);
                return wavPath;
            }
        }

        public static string ResolveOrGenerateTimeSignalPath(int hour, out bool isCustom)
        {
            hour = ((hour % 24) + 24) % 24;
            string custom = FindCustomTimeSignalFile(hour);
            if (!string.IsNullOrEmpty(custom))
            {
                isCustom = true;
                return custom;
            }
            isCustom = false;

            lock (GenLock)
            {
                string wavPath = GetBuiltinCachePath(hour);
                try
                {
                    if (File.Exists(wavPath) && new FileInfo(wavPath).Length > 100000)
                    {
                        return wavPath;
                    }
                }
                catch { }

                GenerateBuiltinTimeSignalWav(hour, wavPath);
                return wavPath;
            }
        }

        private static void GenerateBuiltinPipsOnlyWav(string outputPath)
        {
            const double totalSec = 5.68;
            int totalSamples = (int)Math.Ceiling(totalSec * TargetSampleRate);
            float[] left;
            float[] right;
            RenderRichBassyPipsStereo(totalSamples, applyEndTailFadeAtSec: 5.62, out left, out right);
            SaveStereoWavAtomic(outputPath, left, right);
        }

        private static void GenerateBuiltinTimeSignalWav(int hour, string outputPath)
        {
            // Render optional offline Chinese TTS ("现在是北京时间 X 点整") cleanly first
            float[] ttsMono48k = TrySynthesizeChineseHourAnnouncement(hour);
            double ttsSec = ttsMono48k != null ? (double)ttsMono48k.Length / TargetSampleRate : 0.0;

            // Classic broadcast rhythm with warm bass weight:
            //   0.0s, 1.0s, 2.0s, 3.0s, 4.0s -> 5 deep resonant pips (260ms w/ low thump + natural decay)
            //   5.0s -> 1 warm bass-anchored top-of-hour chime (780ms)
            //   5.65s -> Chinese hour announcement (fallback when user hasn't recorded custom audio)
            //   + 0.25s tail safety pad
            double totalSec = Math.Max(6.05, (ttsMono48k != null ? (5.65 + ttsSec + 0.25) : 5.95));
            int totalSamples = (int)Math.Ceiling(totalSec * TargetSampleRate);
            float[] left;
            float[] right;
            RenderRichBassyPipsStereo(totalSamples, applyEndTailFadeAtSec: -1.0, out left, out right);

            if (ttsMono48k != null && ttsMono48k.Length > 0)
            {
                int startIdx = (int)(5.65 * TargetSampleRate);
                float maxAbs = 0f;
                for (int i = 0; i < ttsMono48k.Length; i++)
                {
                    float a = Math.Abs(ttsMono48k[i]);
                    if (a > maxAbs) maxAbs = a;
                }
                float gain = maxAbs > 0.01f ? Math.Min(2.4f, 0.80f / maxAbs) : 1.0f;
                int copyLen = Math.Min(ttsMono48k.Length, totalSamples - startIdx);
                for (int i = 0; i < copyLen; i++)
                {
                    float v = ttsMono48k[i] * gain;
                    left[startIdx + i] += v;
                    right[startIdx + i] += v;
                }
            }

            // Soft peak limiter / clamp to avoid clipping
            for (int i = 0; i < totalSamples; i++)
            {
                float sl = left[i];
                if (sl > 0.92f) sl = 0.92f;
                else if (sl < -0.92f) sl = -0.92f;
                left[i] = sl;

                float sr = right[i];
                if (sr > 0.92f) sr = 0.92f;
                else if (sr < -0.92f) sr = -0.92f;
                right[i] = sr;
            }

            SaveStereoWavAtomic(outputPath, left, right);
        }

        private static void SaveStereoWavAtomic(string outputPath, float[] left, float[] right)
        {
            string tmpPath = outputPath + ".tmp";
            WriteStereo16BitWav(tmpPath, left, right, TargetSampleRate);
            if (File.Exists(outputPath))
            {
                try { File.Delete(outputPath); } catch { }
            }
            File.Move(tmpPath, outputPath);
        }

        private static void RenderRichBassyPipsStereo(int totalSamples, double applyEndTailFadeAtSec, out float[] outLeft, out float[] outRight)
        {
            float[] bus = new float[totalSamples];

            // 5 deep resonant broadcast pips (0s..4s)
            for (int pip = 0; pip < 5; pip++)
            {
                AddRichPip(bus, pip * 1.0, 0.260);
            }
            // 6th top-of-hour resonant chime (5s)
            AddRichChime(bus, 5.0, 0.780);

            // Light analog console warmth (gentle soft saturation)
            double normTanh = 1.0 / Math.Tanh(1.15);
            for (int i = 0; i < totalSamples; i++)
            {
                bus[i] = (float)(Math.Tanh(bus[i] * 1.15) * normTanh);
            }

            // Asymmetric stereo studio early reflections (1800Hz 1-pole lowpass so tails stay warm, never metallic)
            int[] dL = { (int)(0.013 * TargetSampleRate), (int)(0.027 * TargetSampleRate), (int)(0.043 * TargetSampleRate) };
            float[] gL = { 0.45f, 0.30f, 0.18f };
            int[] dR = { (int)(0.017 * TargetSampleRate), (int)(0.031 * TargetSampleRate), (int)(0.049 * TargetSampleRate) };
            float[] gR = { 0.45f, 0.30f, 0.18f };
            float lpAlpha = (float)(1.0 - Math.Exp(-2.0 * Math.PI * 1800.0 / TargetSampleRate));
            float lpStateL = 0f;
            float lpStateR = 0f;

            outLeft = new float[totalSamples];
            outRight = new float[totalSamples];
            float peak = 0f;
            for (int i = 0; i < totalSamples; i++)
            {
                float tapL = 0f;
                for (int k = 0; k < dL.Length; k++)
                {
                    int idx = i - dL[k];
                    if (idx >= 0) tapL += bus[idx] * gL[k];
                }
                float tapR = 0f;
                for (int k = 0; k < dR.Length; k++)
                {
                    int idx = i - dR[k];
                    if (idx >= 0) tapR += bus[idx] * gR[k];
                }
                lpStateL += lpAlpha * (tapL - lpStateL);
                lpStateR += lpAlpha * (tapR - lpStateR);

                float l = bus[i] * 0.90f + lpStateL * 0.11f;
                float r = bus[i] * 0.90f + lpStateR * 0.11f;
                outLeft[i] = l;
                outRight[i] = r;

                float al = Math.Abs(l);
                float ar = Math.Abs(r);
                if (al > peak) peak = al;
                if (ar > peak) peak = ar;
            }

            // Normalize pips bus to -1.3 dBFS (0.86) for rich, authoritative punch without clipping
            if (peak > 1e-4f)
            {
                float scale = 0.86f / peak;
                for (int i = 0; i < totalSamples; i++)
                {
                    outLeft[i] *= scale;
                    outRight[i] *= scale;
                }
            }

            // Optional smooth fade-out at end of standalone pips track (before custom voice starts)
            if (applyEndTailFadeAtSec > 0.0)
            {
                int fadeStart = Math.Max(0, (int)(applyEndTailFadeAtSec * TargetSampleRate));
                int fadeLen = totalSamples - fadeStart;
                if (fadeLen > 1)
                {
                    for (int i = fadeStart; i < totalSamples; i++)
                    {
                        double u = (double)(i - fadeStart) / (fadeLen - 1);
                        float env = (float)(0.5 + 0.5 * Math.Cos(Math.PI * u));
                        outLeft[i] *= env;
                        outRight[i] *= env;
                    }
                }
            }
        }

        private static void AddRichPip(float[] buf, double startSec, double durSec)
        {
            int start = (int)(startSec * TargetSampleRate);
            int len = (int)(durSec * TargetSampleRate);
            int attack = Math.Max(1, (int)(0.005 * TargetSampleRate));      // 5ms anti-click cosine attack
            int sustainEnd = (int)(0.115 * TargetSampleRate);               // 110ms full resonant sustain
            int endFade = Math.Max(1, (int)(0.010 * TargetSampleRate));     // 10ms tail taper to exact 0
            double invSr = 1.0 / TargetSampleRate;
            double twoPi = 2.0 * Math.PI;

            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = i * invSr;
                double bodyEnv;
                if (i < attack)
                {
                    bodyEnv = 0.5 - 0.5 * Math.Cos(Math.PI * i / attack);
                }
                else if (i <= sustainEnd)
                {
                    bodyEnv = 1.0;
                }
                else
                {
                    double dt = (i - sustainEnd) * invSr;
                    bodyEnv = Math.Exp(-dt * 20.0);
                    if (i > len - endFade)
                    {
                        double u = (double)(len - i) / endFade;
                        bodyEnv *= 0.5 - 0.5 * Math.Cos(Math.PI * u);
                    }
                }

                // Weighted low-end stack: 110Hz sub + 220Hz warm chest + 440Hz core + fast-decaying 880Hz definition
                double core =
                    0.28 * Math.Sin(twoPi * 110.0 * t) +
                    0.44 * Math.Sin(twoPi * 220.0 * t) +
                    0.36 * Math.Sin(twoPi * 440.0 * t) +
                    0.13 * Math.Exp(-t * 8.0) * Math.Sin(twoPi * 880.0 * t);

                // Physical low-end knock transient (135Hz -> 65Hz pitch drop)
                double thumpPhi = twoPi * (65.0 * t + (70.0 / 38.0) * (1.0 - Math.Exp(-t * 38.0)));
                double attackEnv = (i < attack) ? (0.5 - 0.5 * Math.Cos(Math.PI * i / attack)) : 1.0;
                double thump = 0.24 * attackEnv * Math.Exp(-t * 42.0) * Math.Sin(thumpPhi);

                buf[start + i] += (float)(core * bodyEnv + thump);
            }
        }

        private static void AddRichChime(float[] buf, double startSec, double durSec)
        {
            int start = (int)(startSec * TargetSampleRate);
            int len = (int)(durSec * TargetSampleRate);
            int attack = Math.Max(1, (int)(0.005 * TargetSampleRate));
            int endFade = Math.Max(1, (int)(0.060 * TargetSampleRate));
            double invSr = 1.0 / TargetSampleRate;
            double twoPi = 2.0 * Math.PI;

            for (int i = 0; i < len && start + i < buf.Length; i++)
            {
                double t = i * invSr;
                double atk = (i < attack) ? (0.5 - 0.5 * Math.Cos(Math.PI * i / attack)) : 1.0;
                double tailTaper = (i > len - endFade)
                    ? (0.5 - 0.5 * Math.Cos(Math.PI * (len - i) / endFade))
                    : 1.0;

                double lowDecay = Math.Exp(-t * 3.4);
                double highDecay = Math.Exp(-t * 4.4);
                double shimmerDecay = Math.Exp(-t * 7.5);

                double tone =
                    (0.26 * Math.Sin(twoPi * 110.0 * t) +
                     0.38 * Math.Sin(twoPi * 220.0 * t) +
                     0.30 * Math.Sin(twoPi * 440.0 * t)) * lowDecay +
                    0.34 * Math.Sin(twoPi * 880.0 * t) * highDecay +
                    (0.09 * Math.Sin(twoPi * 660.0 * t) +
                     0.06 * Math.Sin(twoPi * 1320.0 * t)) * shimmerDecay;

                // Resonant bass strike transient (150Hz -> 68Hz)
                double thumpPhi = twoPi * (68.0 * t + (82.0 / 30.0) * (1.0 - Math.Exp(-t * 30.0)));
                double thump = 0.26 * Math.Exp(-t * 32.0) * Math.Sin(thumpPhi);

                buf[start + i] += (float)((tone + thump) * atk * tailTaper);
            }
        }

        private static float[] TrySynthesizeChineseHourAnnouncement(int hour)
        {
            try
            {
                using (var synth = new SpeechSynthesizer())
                {
                    // Prefer any installed Chinese voice (e.g. Microsoft Huihui / Yaoyao / Kangkang)
                    var voices = synth.GetInstalledVoices();
                    VoiceInfo zhVoice = null;
                    foreach (var v in voices)
                    {
                        if (!v.Enabled || v.VoiceInfo == null) continue;
                        var cult = v.VoiceInfo.Culture;
                        if (cult != null && cult.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                        {
                            zhVoice = v.VoiceInfo;
                            break;
                        }
                    }
                    if (zhVoice == null) return null;

                    synth.SelectVoice(zhVoice.Name);
                    synth.Rate = 0;
                    synth.Volume = 100;

                    const int ttsRate = 24000;
                    var fmt = new SpeechAudioFormatInfo(ttsRate, AudioBitsPerSample.Sixteen, AudioChannel.Mono);
                    using (var ms = new MemoryStream())
                    {
                        synth.SetOutputToAudioStream(ms, fmt);
                        string text = string.Format("现在是北京时间，{0}点整。", hour);
                        synth.Speak(text);
                        synth.SetOutputToNull();

                        byte[] raw = ms.ToArray();
                        int srcSamples = raw.Length / 2;
                        if (srcSamples <= 0) return null;

                        // Simple linear resample 24kHz mono -> 48kHz mono
                        int dstSamples = srcSamples * 2;
                        float[] dst = new float[dstSamples];
                        for (int i = 0; i < srcSamples; i++)
                        {
                            short s0 = BitConverter.ToInt16(raw, i * 2);
                            short s1 = (i + 1 < srcSamples) ? BitConverter.ToInt16(raw, (i + 1) * 2) : s0;
                            float f0 = s0 / 32768.0f;
                            float f1 = s1 / 32768.0f;
                            dst[i * 2] = f0;
                            dst[i * 2 + 1] = 0.5f * (f0 + f1);
                        }
                        return dst;
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static void WriteStereo16BitWav(string path, float[] left, float[] right, int sampleRate)
        {
            int numChannels = 2;
            int bitsPerSample = 16;
            int blockAlign = numChannels * (bitsPerSample / 8);
            int byteRate = sampleRate * blockAlign;
            int sampleCount = Math.Min(left.Length, right.Length);
            int dataBytes = sampleCount * blockAlign;

            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)numChannels);
                bw.Write(sampleRate);
                bw.Write(byteRate);
                bw.Write((short)blockAlign);
                bw.Write((short)bitsPerSample);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);

                for (int i = 0; i < sampleCount; i++)
                {
                    short vl = (short)Math.Round(left[i] * 32767.0f);
                    short vr = (short)Math.Round(right[i] * 32767.0f);
                    bw.Write(vl);
                    bw.Write(vr);
                }
                fs.Flush(true);
            }
        }

        public static List<string> ScanFolderTracks(string folderPath)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath)) return result;
            try
            {
                var files = Directory.GetFiles(folderPath)
                    .Where(f => SupportedExts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase);
                result.AddRange(files);
            }
            catch { }
            return result;
        }
    }
}
