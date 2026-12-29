using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace LiveDeck
{
    /// <summary>
    /// Authentic broadcast console rectangular/square frosted-acrylic backlit lamp box
    /// (machined metallic bezel, recessed dark gasket, smoked off-state window, warm radial
    /// incandescent glow when active, silk-screened internal legend, and permanent glass sheen).
    /// </summary>
    public sealed class HardwareLampBox : FrameworkElement
    {
        public static readonly DependencyProperty IntensityProperty =
            DependencyProperty.Register(
                "Intensity",
                typeof(double),
                typeof(HardwareLampBox),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty LabelTextProperty =
            DependencyProperty.Register(
                "LabelText",
                typeof(string),
                typeof(HardwareLampBox),
                new FrameworkPropertyMetadata("闪避", FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty LampColorProperty =
            DependencyProperty.Register(
                "LampColor",
                typeof(JewelLampColor),
                typeof(HardwareLampBox),
                new FrameworkPropertyMetadata(JewelLampColor.Amber, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Intensity
        {
            get { return (double)GetValue(IntensityProperty); }
            set { SetValue(IntensityProperty, Math.Max(0.0, Math.Min(1.0, value))); }
        }

        public string LabelText
        {
            get { return (string)GetValue(LabelTextProperty); }
            set { SetValue(LabelTextProperty, value ?? string.Empty); }
        }

        public JewelLampColor LampColor
        {
            get { return (JewelLampColor)GetValue(LampColorProperty); }
            set { SetValue(LampColorProperty, value); }
        }

        private static readonly LinearGradientBrush BezelBrush;
        private static readonly SolidColorBrush BoreShadowBrush;
        private static readonly SolidColorBrush GasketBrush;
        private static readonly Pen OuterSeamPen;
        private static readonly LinearGradientBrush TopSheenBrush;
        private static readonly Pen InnerTopEdgeLitPen;
        private static readonly Pen InnerTopEdgeOffPen;
        private static readonly Typeface LegendTypeface;
        private static readonly Typeface LegendSubTypeface;
        private static readonly Typeface ValueMonoTypeface;

        static HardwareLampBox()
        {
            BezelBrush = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(248, 250, 252), 0.00),
                    new GradientStop(Color.FromRgb(203, 213, 225), 0.30),
                    new GradientStop(Color.FromRgb(100, 116, 139), 0.72),
                    new GradientStop(Color.FromRgb(51, 65, 85), 1.00)
                },
                new Point(0.08, 0.0),
                new Point(0.92, 1.0));
            BezelBrush.Freeze();

            var bore = new SolidColorBrush(Color.FromArgb(90, 15, 23, 42));
            bore.Freeze();
            BoreShadowBrush = bore;

            var gasket = new SolidColorBrush(Color.FromRgb(16, 21, 30));
            gasket.Freeze();
            GasketBrush = gasket;

            var seam = new SolidColorBrush(Color.FromArgb(145, 30, 41, 59));
            seam.Freeze();
            OuterSeamPen = new Pen(seam, 0.7);
            OuterSeamPen.Freeze();

            TopSheenBrush = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(88, 255, 255, 255), 0.00),
                    new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.65),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.00)
                },
                new Point(0.5, 0.0),
                new Point(0.5, 1.0));
            TopSheenBrush.Freeze();

            var topLit = new SolidColorBrush(Color.FromArgb(155, 255, 255, 255));
            topLit.Freeze();
            InnerTopEdgeLitPen = new Pen(topLit, 0.9);
            InnerTopEdgeLitPen.Freeze();

            var topOff = new SolidColorBrush(Color.FromArgb(62, 255, 255, 255));
            topOff.Freeze();
            InnerTopEdgeOffPen = new Pen(topOff, 0.8);
            InnerTopEdgeOffPen.Freeze();

            LegendTypeface = new Typeface(
                new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontStyles.Normal,
                FontWeights.Bold,
                FontStretches.Normal);
            LegendSubTypeface = new Typeface(
                new FontFamily("Microsoft YaHei UI, Segoe UI"),
                FontStyles.Normal,
                FontWeights.SemiBold,
                FontStretches.Normal);
            ValueMonoTypeface = new Typeface(
                new FontFamily("Consolas, Cascadia Mono, Microsoft YaHei UI"),
                FontStyles.Normal,
                FontWeights.Bold,
                FontStretches.Normal);
        }

        private static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb(
                (byte)Math.Round(a.A + (b.A - a.A) * t),
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private void GetPalette(
            out Color offCore, out Color offMid, out Color offRim, out Color offText,
            out Color onCore, out Color onMid, out Color onRim, out Color onText, out Color spill)
        {
            switch (LampColor)
            {
                case JewelLampColor.Red:
                    offCore = Color.FromRgb(82, 26, 30);
                    offMid = Color.FromRgb(46, 13, 16);
                    offRim = Color.FromRgb(22, 6, 8);
                    offText = Color.FromRgb(176, 114, 118);
                    onCore = Color.FromRgb(255, 232, 228);
                    onMid = Color.FromRgb(239, 68, 68);
                    onRim = Color.FromRgb(153, 27, 27);
                    onText = Color.FromRgb(48, 8, 10);
                    spill = Color.FromRgb(239, 68, 68);
                    break;
                case JewelLampColor.Green:
                    offCore = Color.FromRgb(22, 70, 46);
                    offMid = Color.FromRgb(12, 38, 25);
                    offRim = Color.FromRgb(6, 18, 12);
                    offText = Color.FromRgb(112, 168, 138);
                    onCore = Color.FromRgb(225, 255, 238);
                    onMid = Color.FromRgb(34, 197, 94);
                    onRim = Color.FromRgb(21, 128, 61);
                    onText = Color.FromRgb(6, 40, 20);
                    spill = Color.FromRgb(34, 197, 94);
                    break;
                default: // Amber
                    offCore = Color.FromRgb(74, 51, 24);
                    offMid = Color.FromRgb(43, 29, 13);
                    offRim = Color.FromRgb(21, 13, 5);
                    offText = Color.FromRgb(168, 137, 94);
                    onCore = Color.FromRgb(255, 251, 235);
                    onMid = Color.FromRgb(245, 158, 11);
                    onRim = Color.FromRgb(180, 83, 9);
                    onText = Color.FromRgb(28, 17, 4);
                    spill = Color.FromRgb(245, 158, 11);
                    break;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 16.0 || h <= 10.0) return;

            double t = Math.Max(0.0, Math.Min(1.0, Intensity));
            Color offCore, offMid, offRim, offText;
            Color onCore, onMid, onRim, onText, spill;
            GetPalette(out offCore, out offMid, out offRim, out offText,
                       out onCore, out onMid, out onRim, out onText, out spill);

            double padX = Math.Min(5.0, w * 0.06);
            double padY = Math.Min(3.5, h * 0.13);
            Rect bezelRect = new Rect(padX, padY, Math.Max(8.0, w - padX * 2.0), Math.Max(8.0, h - padY * 2.0));
            Rect gasketRect = new Rect(bezelRect.X + 1.8, bezelRect.Y + 1.8, Math.Max(4.0, bezelRect.Width - 3.6), Math.Max(4.0, bezelRect.Height - 3.6));
            Rect lensRect = new Rect(gasketRect.X + 1.1, gasketRect.Y + 1.1, Math.Max(2.0, gasketRect.Width - 2.2), Math.Max(2.0, gasketRect.Height - 2.2));
            Point center = new Point(w * 0.5, h * 0.5);

            // 1. Ambient optical spill bloom cast onto console panel when lit
            if (t > 0.02)
            {
                var spillBrush = new RadialGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb((byte)Math.Round(135.0 * t), spill.R, spill.G, spill.B), 0.0),
                        new GradientStop(Color.FromArgb((byte)Math.Round(55.0 * t), spill.R, spill.G, spill.B), 0.58),
                        new GradientStop(Color.FromArgb(0, spill.R, spill.G, spill.B), 1.0)
                    });
                spillBrush.MappingMode = BrushMappingMode.Absolute;
                spillBrush.Center = center;
                spillBrush.GradientOrigin = center;
                spillBrush.RadiusX = w * 0.56;
                spillBrush.RadiusY = h * 0.72;
                dc.DrawRoundedRectangle(spillBrush, null, new Rect(0, 0, w, h), 8.0, 8.0);
            }

            // 2. Recessed panel shadow + machined metallic bezel + dark rubber gasket
            Rect shadowRect = new Rect(bezelRect.X, bezelRect.Y + 0.9, bezelRect.Width, bezelRect.Height);
            dc.DrawRoundedRectangle(BoreShadowBrush, null, shadowRect, 5.2, 5.2);
            dc.DrawRoundedRectangle(BezelBrush, OuterSeamPen, bezelRect, 5.0, 5.0);
            dc.DrawRoundedRectangle(GasketBrush, null, gasketRect, 3.6, 3.6);

            // 3. Smoked translucent frosted acrylic window with radial internal illumination
            Color cCore = Lerp(offCore, onCore, t);
            Color cMid = Lerp(offMid, onMid, t);
            Color cRim = Lerp(offRim, onRim, t);

            var lensBrush = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(cCore, 0.00),
                    new GradientStop(cMid, 0.58),
                    new GradientStop(cRim, 1.00)
                });
            lensBrush.MappingMode = BrushMappingMode.Absolute;
            lensBrush.Center = center;
            lensBrush.GradientOrigin = new Point(center.X, center.Y - lensRect.Height * 0.08);
            lensBrush.RadiusX = lensRect.Width * 0.62;
            lensBrush.RadiusY = lensRect.Height * 0.85;
            dc.DrawRoundedRectangle(lensBrush, null, lensRect, 2.8, 2.8);

            // Internal silk-screened legend text (supports bold 1-line standby and crisp 2-line live dB readout)
            string label = LabelText ?? string.Empty;
            if (!string.IsNullOrEmpty(label))
            {
                double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
                Color cText = Lerp(offText, onText, t);
                var textBrush = new SolidColorBrush(cText);
                double tx = lensRect.X + lensRect.Width * 0.5;
                int nl = label.IndexOf('\n');
                if (nl > 0 && lensRect.Height >= 26.0)
                {
                    string topLine = label.Substring(0, nl);
                    string botLine = label.Substring(nl + 1);
                    var ftTop = new FormattedText(
                        topLine,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        LegendSubTypeface,
                        9.2,
                        textBrush,
                        dpi);
                    ftTop.TextAlignment = TextAlignment.Center;
                    var ftBot = new FormattedText(
                        botLine,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        ValueMonoTypeface,
                        botLine.Length >= 6 ? 11.5 : 12.5,
                        textBrush,
                        dpi);
                    ftBot.TextAlignment = TextAlignment.Center;
                    double gap = 1.0;
                    double totalH = ftTop.Height + gap + ftBot.Height;
                    double startY = lensRect.Y + (lensRect.Height - totalH) * 0.5 - 0.5;
                    dc.DrawText(ftTop, new Point(tx, startY));
                    dc.DrawText(ftBot, new Point(tx, startY + ftTop.Height + gap));
                }
                else
                {
                    double fontSize;
                    if (lensRect.Height >= 28.0)
                    {
                        fontSize = label.Length >= 5 ? 10.5 : 12.0;
                    }
                    else
                    {
                        fontSize = label.Length >= 6 ? 9.0 : (label.Length == 5 ? 9.5 : 10.8);
                    }
                    var ft = new FormattedText(
                        label,
                        CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight,
                        LegendTypeface,
                        fontSize,
                        textBrush,
                        dpi);
                    ft.TextAlignment = TextAlignment.Center;
                    double ty = lensRect.Y + (lensRect.Height - ft.Height) * 0.5 - 0.3;
                    dc.DrawText(ft, new Point(tx, ty));
                }
            }

            // 4. Permanent curved acrylic upper sheen & crisp inner top highlight
            dc.PushClip(new RectangleGeometry(lensRect, 2.8, 2.8));
            double sheenH = lensRect.Height * 0.42;
            dc.DrawRectangle(TopSheenBrush, null, new Rect(lensRect.X, lensRect.Y, lensRect.Width, sheenH));
            dc.Pop();

            Pen topEdge = (t > 0.35) ? InnerTopEdgeLitPen : InnerTopEdgeOffPen;
            dc.DrawLine(topEdge,
                new Point(lensRect.X + 2.5, lensRect.Y + 0.6),
                new Point(lensRect.Right - 2.5, lensRect.Y + 0.6));

            // Subtle lower inner vignette lip for genuine plastic cover depth
            var botPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)Math.Round(105.0 - 45.0 * t), 0, 0, 0)), 0.8);
            dc.DrawLine(botPen,
                new Point(lensRect.X + 2.5, lensRect.Bottom - 0.6),
                new Point(lensRect.Right - 2.5, lensRect.Bottom - 0.6));
        }
    }
}
