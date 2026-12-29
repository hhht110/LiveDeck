using System;
using System.Windows;
using System.Windows.Media;

namespace LiveDeck
{
    public enum JewelLampColor
    {
        Amber,
        Red,
        Green
    }

    /// <summary>
    /// Photorealistic studio console jewel LED indicator with a machined chrome bezel,
    /// dark rubber seating gasket, smoked translucent domed acrylic/glass lens,
    /// internal caustic bounce, ambient panel spill, and permanent specular glass reflection.
    /// </summary>
    public sealed class HardwareJewelLed : FrameworkElement
    {
        public static readonly DependencyProperty IntensityProperty =
            DependencyProperty.Register(
                "Intensity",
                typeof(double),
                typeof(HardwareJewelLed),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty LampColorProperty =
            DependencyProperty.Register(
                "LampColor",
                typeof(JewelLampColor),
                typeof(HardwareJewelLed),
                new FrameworkPropertyMetadata(JewelLampColor.Amber, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty LensDiameterProperty =
            DependencyProperty.Register(
                "LensDiameter",
                typeof(double),
                typeof(HardwareJewelLed),
                new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Intensity
        {
            get { return (double)GetValue(IntensityProperty); }
            set { SetValue(IntensityProperty, Math.Max(0.0, Math.Min(1.0, value))); }
        }

        public JewelLampColor LampColor
        {
            get { return (JewelLampColor)GetValue(LampColorProperty); }
            set { SetValue(LampColorProperty, value); }
        }

        public double LensDiameter
        {
            get { return (double)GetValue(LensDiameterProperty); }
            set { SetValue(LensDiameterProperty, value); }
        }

        private static readonly LinearGradientBrush BezelOuterBrush;
        private static readonly LinearGradientBrush BezelInnerLipBrush;
        private static readonly SolidColorBrush BoreShadowBrush;
        private static readonly SolidColorBrush GasketBrush;
        private static readonly SolidColorBrush SpecularPinBrush;
        private static readonly LinearGradientBrush SpecularArcBrush;
        private static readonly Pen OuterSeamPen;

        static HardwareJewelLed()
        {
            BezelOuterBrush = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(248, 250, 252), 0.00),
                    new GradientStop(Color.FromRgb(203, 213, 225), 0.30),
                    new GradientStop(Color.FromRgb(100, 116, 139), 0.68),
                    new GradientStop(Color.FromRgb(51, 65, 85), 1.00)
                },
                new Point(0.12, 0.12),
                new Point(0.88, 0.88));
            BezelOuterBrush.Freeze();

            BezelInnerLipBrush = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromRgb(42, 52, 66), 0.00),
                    new GradientStop(Color.FromRgb(100, 116, 139), 0.45),
                    new GradientStop(Color.FromRgb(226, 232, 240), 0.85),
                    new GradientStop(Color.FromRgb(241, 245, 249), 1.00)
                },
                new Point(0.15, 0.15),
                new Point(0.85, 0.85));
            BezelInnerLipBrush.Freeze();

            var bore = new SolidColorBrush(Color.FromArgb(95, 15, 23, 42));
            bore.Freeze();
            BoreShadowBrush = bore;

            var gasket = new SolidColorBrush(Color.FromRgb(16, 20, 28));
            gasket.Freeze();
            GasketBrush = gasket;

            var seam = new SolidColorBrush(Color.FromArgb(140, 30, 41, 59));
            seam.Freeze();
            OuterSeamPen = new Pen(seam, 0.6);
            OuterSeamPen.Freeze();

            var pin = new SolidColorBrush(Color.FromArgb(165, 255, 255, 255));
            pin.Freeze();
            SpecularPinBrush = pin;

            SpecularArcBrush = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(235, 255, 255, 255), 0.0),
                    new GradientStop(Color.FromArgb(145, 255, 255, 255), 0.55),
                    new GradientStop(Color.FromArgb(15, 255, 255, 255), 1.0)
                },
                new Point(0.0, 0.0),
                new Point(0.8, 1.0));
            SpecularArcBrush.Freeze();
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
            out Color offCore, out Color offMid, out Color offRim, out Color offCaustic,
            out Color onHot, out Color onCore, out Color onMid, out Color onRim, out Color onCaustic, out Color spill)
        {
            switch (LampColor)
            {
                case JewelLampColor.Red:
                    offCore = Color.FromRgb(104, 30, 36);
                    offMid = Color.FromRgb(58, 14, 18);
                    offRim = Color.FromRgb(24, 5, 7);
                    offCaustic = Color.FromArgb(85, 165, 58, 62);
                    onHot = Color.FromRgb(255, 245, 242);
                    onCore = Color.FromRgb(255, 107, 94);
                    onMid = Color.FromRgb(220, 38, 38);
                    onRim = Color.FromRgb(127, 29, 29);
                    onCaustic = Color.FromArgb(200, 254, 202, 202);
                    spill = Color.FromRgb(239, 68, 68);
                    break;
                case JewelLampColor.Green:
                    offCore = Color.FromRgb(22, 82, 52);
                    offMid = Color.FromRgb(11, 46, 28);
                    offRim = Color.FromRgb(5, 20, 12);
                    offCaustic = Color.FromArgb(80, 62, 160, 105);
                    onHot = Color.FromRgb(240, 255, 246);
                    onCore = Color.FromRgb(110, 231, 183);
                    onMid = Color.FromRgb(22, 163, 74);
                    onRim = Color.FromRgb(20, 83, 45);
                    onCaustic = Color.FromArgb(190, 187, 247, 208);
                    spill = Color.FromRgb(34, 197, 94);
                    break;
                default: // Amber
                    offCore = Color.FromRgb(108, 72, 28);
                    offMid = Color.FromRgb(56, 36, 14);
                    offRim = Color.FromRgb(22, 14, 6);
                    offCaustic = Color.FromArgb(95, 178, 124, 48);
                    onHot = Color.FromRgb(255, 252, 232);
                    onCore = Color.FromRgb(253, 214, 62);
                    onMid = Color.FromRgb(234, 128, 12);
                    onRim = Color.FromRgb(146, 64, 14);
                    onCaustic = Color.FromArgb(215, 254, 240, 138);
                    spill = Color.FromRgb(245, 158, 11);
                    break;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 4.0 || h <= 4.0) return;

            double cx = w * 0.5;
            double cy = h * 0.5;
            Point center = new Point(cx, cy);

            double maxD = Math.Min(w, h);
            double bezelD = Math.Min(maxD, LensDiameter > 4.0 ? LensDiameter : maxD);
            double bezelR = bezelD * 0.5;
            double innerLipR = bezelR * 0.80;
            double gasketR = bezelR * 0.72;
            double lensR = bezelR * 0.65;

            double t = Math.Max(0.0, Math.Min(1.0, Intensity));

            Color offCore, offMid, offRim, offCaustic;
            Color onHot, onCore, onMid, onRim, onCaustic, spill;
            GetPalette(out offCore, out offMid, out offRim, out offCaustic,
                       out onHot, out onCore, out onMid, out onRim, out onCaustic, out spill);

            // 1. Ambient optical spill onto the console panel (smoothly scales with intensity)
            if (t > 0.02)
            {
                double spillR = Math.Min(maxD * 0.58, bezelR * 1.65);
                byte a0 = (byte)Math.Round(150.0 * t);
                byte a1 = (byte)Math.Round(65.0 * t);
                var spillBrush = new RadialGradientBrush(
                    new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(a0, spill.R, spill.G, spill.B), 0.0),
                        new GradientStop(Color.FromArgb(a1, spill.R, spill.G, spill.B), 0.52),
                        new GradientStop(Color.FromArgb(0, spill.R, spill.G, spill.B), 1.0)
                    });
                spillBrush.Center = center;
                spillBrush.GradientOrigin = center;
                spillBrush.RadiusX = spillR;
                spillBrush.RadiusY = spillR;
                spillBrush.MappingMode = BrushMappingMode.Absolute;
                dc.DrawEllipse(spillBrush, null, center, spillR, spillR);
            }

            // 2. Counterbored panel shadow + machined chrome bezel + inner beveled lip + dark gasket
            dc.DrawEllipse(BoreShadowBrush, null, new Point(cx, cy + 0.8), bezelR + 0.7, bezelR + 0.7);
            dc.DrawEllipse(BezelOuterBrush, OuterSeamPen, center, bezelR, bezelR);
            dc.DrawEllipse(BezelInnerLipBrush, null, center, innerLipR, innerLipR);
            dc.DrawEllipse(GasketBrush, null, center, gasketR, gasketR);

            // 3. Smoked translucent domed acrylic/glass lens (rich 3D radial gradient)
            Color cHot = Lerp(offCore, onHot, t);
            Color cCore = Lerp(offCore, onCore, t);
            Color cMid = Lerp(offMid, onMid, t);
            Color cRim = Lerp(offRim, onRim, t);

            Point lensOrigin = new Point(cx - lensR * 0.24, cy - lensR * 0.26);
            var lensBrush = new RadialGradientBrush(
                new GradientStopCollection
                {
                    new GradientStop(cHot, 0.00),
                    new GradientStop(cCore, 0.34),
                    new GradientStop(cMid, 0.72),
                    new GradientStop(cRim, 1.00)
                });
            lensBrush.MappingMode = BrushMappingMode.Absolute;
            lensBrush.Center = center;
            lensBrush.GradientOrigin = lensOrigin;
            lensBrush.RadiusX = lensR * 1.15;
            lensBrush.RadiusY = lensR * 1.15;
            dc.DrawEllipse(lensBrush, null, center, lensR, lensR);

            // Subtle concentric Fresnel diffuser ring (mimics real molded glass jewel hood)
            double fresnelAlpha = 26.0 + 42.0 * t;
            var fresnelPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)fresnelAlpha, cHot.R, cHot.G, cHot.B)), Math.Max(0.45, lensR * 0.08));
            dc.DrawEllipse(null, fresnelPen, center, lensR * 0.62, lensR * 0.62);

            // 4. Lower-right internal caustic bounce arc inside the acrylic dome
            Color cCaustic = Lerp(offCaustic, onCaustic, t);
            var causticGeo = new StreamGeometry();
            using (var ctx = causticGeo.Open())
            {
                double cr = lensR * 0.76;
                Point p0 = new Point(cx - cr * 0.15, cy + cr * 0.96);
                Point p1 = new Point(cx + cr * 0.94, cy + cr * 0.05);
                ctx.BeginFigure(p0, false, false);
                ctx.ArcTo(p1, new Size(cr, cr), 0, false, SweepDirection.Counterclockwise, true, false);
            }
            causticGeo.Freeze();
            var causticPen = new Pen(new SolidColorBrush(cCaustic), Math.Max(0.7, lensR * 0.22));
            causticPen.StartLineCap = PenLineCap.Round;
            causticPen.EndLineCap = PenLineCap.Round;
            dc.DrawGeometry(null, causticPen, causticGeo);

            // 5. Permanent convex glass specular crescent reflection (10:30 o'clock) + crisp pin glint
            var specOval = new EllipseGeometry(
                new Point(cx - lensR * 0.28, cy - lensR * 0.34),
                lensR * 0.44,
                lensR * 0.25,
                new RotateTransform(-36.0, cx - lensR * 0.28, cy - lensR * 0.34));
            specOval.Freeze();
            dc.PushClip(new EllipseGeometry(center, lensR * 0.92, lensR * 0.92));
            dc.DrawGeometry(SpecularArcBrush, null, specOval);
            dc.Pop();

            // Delicate bright pin reflection (gives undeniable dome curvature)
            double pinR = Math.Max(0.55, lensR * 0.14);
            dc.DrawEllipse(SpecularPinBrush, null, new Point(cx + lensR * 0.34, cy - lensR * 0.38), pinR, pinR);

            // Extra subtle glass rim shadow around inner perimeter for depth
            var rimPen = new Pen(new SolidColorBrush(Color.FromArgb(115, 0, 0, 0)), Math.Max(0.45, lensR * 0.08));
            dc.DrawEllipse(null, rimPen, center, lensR - 0.15, lensR - 0.15);
        }
    }
}
