using System;
using System.Collections.Generic;

namespace LiveDeck
{
    public sealed class EqPresetItem
    {
        public string Name { get; set; }
        public float[] BandsDb { get; set; }
        public float PreampDb { get; set; }
        public float StereoWidth { get; set; }
    }

    public static class EqPresets
    {
        public const int BandCount = 20;

        public static readonly string[] BandLabels =
        {
            "<31", "44", "63", "88", "125",
            "180", "250", "355", "500", "710",
            "1k", "1.4k", "2k", "2.8k", "4k",
            "5.6k", "8k", "11.3k", "16k", ">22k"
        };

        public const string CustomName = "自定义";
        public const string MasterCarName = "车载音乐 15.60.3.9.2.2（我的大师预设）";

        public static readonly List<EqPresetItem> All = new List<EqPresetItem>
        {
            new EqPresetItem
            {
                Name = "原声直通（默认）",
                BandsDb = new float[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                PreampDb = 0.0f,
                StereoWidth = 1.00f
            },
            new EqPresetItem
            {
                Name = MasterCarName,
                // Fused directly from local Audition EffectPresets.xml (30-band GEQ + FFT + PEQ + Stereo Expander)
                BandsDb = new float[] { 0.7f, 2.6f, 1.9f, 1.6f, -1.2f, -0.5f, -1.2f, 0.3f, -1.2f, 0.1f, -1.9f, -0.3f, 0.8f, 1.0f, 0.3f, 3.7f, 5.4f, 5.3f, 4.4f, 8.2f },
                PreampDb = -2.0f,
                StereoWidth = 1.35f
            },
            new EqPresetItem
            {
                Name = "车载音乐 15.60.3.9.2（重低音版）",
                // Fused from local Audition EffectPresets.xml (deeper <31 Hz sub-bass)
                BandsDb = new float[] { 1.5f, 2.8f, 2.0f, 1.6f, -1.2f, -0.5f, -1.2f, 0.3f, -1.2f, 0.1f, -1.9f, -0.3f, 0.8f, 1.0f, 0.3f, 3.7f, 5.4f, 5.3f, 4.4f, 8.2f },
                PreampDb = -2.0f,
                StereoWidth = 1.35f
            },
            new EqPresetItem
            {
                Name = "人声清晰（Vocal Clear）",
                BandsDb = new float[] { -2.0f, -1.5f, -0.5f, 0.0f, -1.0f, -1.5f, -1.0f, 0.0f, 0.5f, 1.0f, 1.5f, 2.5f, 3.5f, 4.0f, 3.5f, 2.5f, 1.5f, 1.0f, 0.5f, 0.0f },
                PreampDb = -1.0f,
                StereoWidth = 1.05f
            },
            new EqPresetItem
            {
                Name = "DJ 舞曲（Club / EDM）",
                BandsDb = new float[] { 3.5f, 4.5f, 4.0f, 2.5f, 0.5f, -1.0f, -1.5f, -1.0f, -0.5f, 0.0f, 0.5f, 1.0f, 1.5f, 2.0f, 2.5f, 3.5f, 4.5f, 4.0f, 3.0f, 2.0f },
                PreampDb = -2.5f,
                StereoWidth = 1.25f
            },
            new EqPresetItem
            {
                Name = "流行精选（Pop Studio）",
                BandsDb = new float[] { 1.0f, 2.0f, 2.5f, 1.5f, 0.5f, -0.5f, -1.0f, -0.5f, 0.0f, 0.5f, 1.0f, 1.5f, 2.0f, 2.5f, 2.0f, 2.5f, 3.0f, 2.5f, 1.5f, 1.0f },
                PreampDb = -1.5f,
                StereoWidth = 1.15f
            },
            new EqPresetItem
            {
                Name = "低音炮 / 慢摇（Deep Bass）",
                BandsDb = new float[] { 4.5f, 5.5f, 4.5f, 3.0f, 1.5f, 0.0f, -1.0f, -0.5f, 0.0f, 0.0f, 0.0f, 0.5f, 1.0f, 1.0f, 1.5f, 2.0f, 2.5f, 2.0f, 1.5f, 1.0f },
                PreampDb = -3.0f,
                StereoWidth = 1.20f
            }
        };

        public static float[] CloneBands(float[] src)
        {
            var dst = new float[BandCount];
            if (src != null)
            {
                Array.Copy(src, dst, Math.Min(BandCount, src.Length));
            }
            return dst;
        }

        public static EqPresetItem FindByName(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Name, name, StringComparison.Ordinal)) return All[i];
            }
            return null;
        }

        public static EqPresetItem GetDefaultMasterPreset()
        {
            return FindByName(MasterCarName) ?? All[0];
        }
    }
}
