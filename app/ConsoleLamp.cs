using System.Windows;
using System.Windows.Media;

namespace LiveDeck
{
    public static class ConsoleLamp
    {
        public static readonly DependencyProperty GlowBrushProperty =
            DependencyProperty.RegisterAttached(
                "GlowBrush",
                typeof(Brush),
                typeof(ConsoleLamp),
                new PropertyMetadata(Brushes.Transparent));

        public static Brush GetGlowBrush(DependencyObject obj) => (Brush)obj.GetValue(GlowBrushProperty);
        public static void SetGlowBrush(DependencyObject obj, Brush value) => obj.SetValue(GlowBrushProperty, value);

        public static readonly DependencyProperty GlowOpacityProperty =
            DependencyProperty.RegisterAttached(
                "GlowOpacity",
                typeof(double),
                typeof(ConsoleLamp),
                new PropertyMetadata(0.0));

        public static double GetGlowOpacity(DependencyObject obj) => (double)obj.GetValue(GlowOpacityProperty);
        public static void SetGlowOpacity(DependencyObject obj, double value) => obj.SetValue(GlowOpacityProperty, value);

        public static readonly DependencyProperty IsLitProperty =
            DependencyProperty.RegisterAttached(
                "IsLit",
                typeof(bool),
                typeof(ConsoleLamp),
                new PropertyMetadata(false));

        public static bool GetIsLit(DependencyObject obj) => (bool)obj.GetValue(IsLitProperty);
        public static void SetIsLit(DependencyObject obj, bool value) => obj.SetValue(IsLitProperty, value);
    }
}
