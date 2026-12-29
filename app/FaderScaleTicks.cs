using System;
using System.Windows;
using System.Windows.Media;

namespace LiveDeck
{
    public sealed class FaderScaleTicks : FrameworkElement
    {
        private static readonly Pen MajorTickPen;
        private static readonly Pen MinorTickPen;

        static FaderScaleTicks()
        {
            var majorBr = new SolidColorBrush(Color.FromRgb(166, 180, 198));
            majorBr.Freeze();
            MajorTickPen = new Pen(majorBr, 1.0);
            MajorTickPen.Freeze();

            var minorBr = new SolidColorBrush(Color.FromRgb(203, 213, 225));
            minorBr.Freeze();
            MinorTickPen = new Pen(minorBr, 1.0);
            MinorTickPen.Freeze();
        }

        public FaderScaleTicks()
        {
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 30 || h < 8) return;

            const double padX = 11.0; // Matches thumb half-width so ticks align with cap center
            double span = w - padX * 2.0;
            double cy = h * 0.5;
            const int tickCount = 20; // 21 marks: 0%, 5%, 10% ... 100%

            for (int i = 0; i <= tickCount; i++)
            {
                bool isMajor = (i % 5 == 0);
                double x = Math.Round(padX + (span * i) / tickCount) + 0.5;
                double half = isMajor ? 8.0 : 5.0;
                Pen pen = isMajor ? MajorTickPen : MinorTickPen;

                // Top tick segment
                dc.DrawLine(pen, new Point(x, cy - half), new Point(x, cy - 3.0));
                // Bottom tick segment
                dc.DrawLine(pen, new Point(x, cy + 3.0), new Point(x, cy + half));
            }
        }
    }
}
