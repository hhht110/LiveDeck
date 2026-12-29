using System;
using System.Windows;
using System.Windows.Media;

namespace LiveDeck
{
    public sealed class LedVuMeterBar : FrameworkElement
    {
        public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
            "Level",
            typeof(double),
            typeof(LedVuMeterBar),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private const int SegmentCount = 30;
        private const int PeakHoldTickCount = 18; // ~0.6s at 30Hz
        private const double PeakDecayPerTick = 0.025;

        private static readonly Brush HousingBgBrush;
        private static readonly Pen HousingBorderPen;
        private static readonly Brush OffCellBrush;
        private static readonly Brush GreenOnBrush;
        private static readonly Brush GreenBrightBrush;
        private static readonly Brush AmberOnBrush;
        private static readonly Brush RedOnBrush;

        private double _peakNorm;
        private int _peakHoldTicks;
        private double _lastRenderedNorm = -1.0;
        private double _lastRenderedPeakNorm = -1.0;

        static LedVuMeterBar()
        {
            HousingBgBrush = Freeze(Color.FromRgb(42, 50, 64));
            var borderBr = Freeze(Color.FromRgb(28, 35, 46));
            HousingBorderPen = new Pen(borderBr, 1.0);
            HousingBorderPen.Freeze();

            OffCellBrush = Freeze(Color.FromRgb(64, 74, 92));
            GreenOnBrush = Freeze(Color.FromRgb(34, 197, 94));
            GreenBrightBrush = Freeze(Color.FromRgb(74, 222, 128));
            AmberOnBrush = Freeze(Color.FromRgb(245, 158, 11));
            RedOnBrush = Freeze(Color.FromRgb(239, 68, 68));
        }

        private static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public LedVuMeterBar()
        {
            SnapsToDevicePixels = true;
            ClipToBounds = true;
        }

        public double Level
        {
            get { return (double)GetValue(LevelProperty); }
            set
            {
                double v = value;
                if (double.IsNaN(v) || v < 0.0) v = 0.0;
                if (v > 1.0) v = 1.0;
                if (Math.Abs(v - Level) > 0.0004)
                {
                    SetValue(LevelProperty, v);
                }
            }
        }

        private static double ToMeterNormalized(double linearLevel)
        {
            if (double.IsNaN(linearLevel) || linearLevel <= 0.00398) return 0.0; // <= -48 dBFS
            double clamped = Math.Min(1.0, linearLevel);
            double db = 20.0 * Math.Log10(clamped);
            if (db <= -48.0) return 0.0;
            double norm;
            if (db <= -24.0)
            {
                norm = (db + 48.0) / 24.0 * (2.0 / 6.0);
            }
            else
            {
                norm = (2.0 / 6.0) + (db + 24.0) / 24.0 * (4.0 / 6.0);
            }
            if (norm < 0.0) return 0.0;
            if (norm > 1.0) return 1.0;
            return norm;
        }

        public void UpdateLevel(double level)
        {
            double v = level;
            if (double.IsNaN(v) || v < 0.0) v = 0.0;
            if (v > 1.0) v = 1.0;

            double prevLevel = Level;
            double norm = ToMeterNormalized(v);
            double prevPeak = _peakNorm;

            if (norm >= _peakNorm)
            {
                _peakNorm = norm;
                _peakHoldTicks = PeakHoldTickCount;
            }
            else if (_peakHoldTicks > 0)
            {
                _peakHoldTicks--;
            }
            else
            {
                _peakNorm = Math.Max(norm, _peakNorm - PeakDecayPerTick);
            }

            if (Math.Abs(v - prevLevel) > 0.0004)
            {
                SetValue(LevelProperty, v);
            }

            int prevLit = ComputeLitCount(_lastRenderedNorm);
            int curLit = ComputeLitCount(norm);
            int prevPeakIdx = ComputePeakIndex(_lastRenderedPeakNorm);
            int curPeakIdx = ComputePeakIndex(_peakNorm);

            if (Math.Abs(norm - _lastRenderedNorm) > 0.002 ||
                Math.Abs(_peakNorm - prevPeak) > 0.002 ||
                curLit != prevLit ||
                curPeakIdx != prevPeakIdx)
            {
                _lastRenderedNorm = norm;
                _lastRenderedPeakNorm = _peakNorm;
                InvalidateVisual();
            }
        }

        public void Reset()
        {
            Level = 0.0;
            _peakNorm = 0.0;
            _peakHoldTicks = 0;
            _lastRenderedNorm = 0.0;
            _lastRenderedPeakNorm = 0.0;
            InvalidateVisual();
        }

        private static int ComputeLitCount(double norm)
        {
            if (norm <= 0.015) return 0;
            int count = (int)Math.Round(norm * SegmentCount);
            if (count < 1) count = 1;
            if (count > SegmentCount) count = SegmentCount;
            return count;
        }

        private static int ComputePeakIndex(double peakNorm)
        {
            if (peakNorm <= 0.02) return -1;
            return Math.Min(SegmentCount - 1, Math.Max(0, (int)Math.Round(peakNorm * SegmentCount) - 1));
        }

        private static Brush GetZoneBrush(int index)
        {
            if (index >= 26) return RedOnBrush;         // >= -3.2 dB
            if (index >= 20) return AmberOnBrush;       // >= -8 dB
            if (index >= 15) return GreenBrightBrush;   // >= -16 dB
            return GreenOnBrush;                        // -48 .. -16 dB
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 20 || h < 6) return;

            // Recessed dark charcoal metallic pill housing
            var housingRect = new Rect(0.5, 0.5, Math.Max(1.0, w - 1.0), Math.Max(1.0, h - 1.0));
            dc.DrawRoundedRectangle(HousingBgBrush, HousingBorderPen, housingRect, 4.5, 4.5);

            const double padX = 3.5;
            const double padY = 2.5;
            const double gap = 1.6;
            double innerW = Math.Max(1.0, w - padX * 2.0);
            double cellW = (innerW - gap * (SegmentCount - 1)) / SegmentCount;
            double cellH = Math.Max(2.0, h - padY * 2.0);
            if (cellW < 1.2) return;

            double norm = ToMeterNormalized(Level);
            _lastRenderedNorm = norm;
            _lastRenderedPeakNorm = _peakNorm;

            int litCount = ComputeLitCount(norm);
            int peakIdx = ComputePeakIndex(_peakNorm);

            for (int i = 0; i < SegmentCount; i++)
            {
                double x = padX + i * (cellW + gap);
                var cellRect = new Rect(x, padY, cellW, cellH);
                Brush br;
                if (i < litCount || i == peakIdx)
                {
                    br = GetZoneBrush(i);
                }
                else
                {
                    br = OffCellBrush;
                }
                dc.DrawRoundedRectangle(br, null, cellRect, 1.2, 1.2);
            }
        }
    }
}
