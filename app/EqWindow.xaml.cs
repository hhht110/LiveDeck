using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LiveDeck
{
    public partial class EqWindow : Window
    {
        private static readonly SolidColorBrush BrushPos;
        private static readonly SolidColorBrush BrushNeg;
        private static readonly SolidColorBrush BrushZero;
        private static readonly SolidColorBrush BrushFreq;

        static EqWindow()
        {
            BrushPos = FreezeBrush(Color.FromRgb(52, 211, 153));
            BrushNeg = FreezeBrush(Color.FromRgb(251, 191, 36));
            BrushZero = FreezeBrush(Color.FromRgb(148, 163, 184));
            BrushFreq = FreezeBrush(Color.FromRgb(203, 213, 225));
        }

        private static SolidColorBrush FreezeBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private readonly Slider[] _sliders = new Slider[EqPresets.BandCount];
        private readonly TextBlock[] _valLabels = new TextBlock[EqPresets.BandCount];
        private readonly AppSettings _settings;
        private readonly Action _onChanged;
        private bool _updatingUi = true;
        public bool AllowClose { get; set; }

        public EqWindow(AppSettings settings, Action onChanged)
        {
            InitializeComponent();
            _settings = settings;
            _onChanged = onChanged;

            BuildBandSliders();
            PopulatePresetCombo();
            SyncFromSettings();
        }

        private void BuildBandSliders()
        {
            BandsGrid.Children.Clear();
            var sliderStyle = (Style)FindResource("VerticalEqSlider");

            for (int i = 0; i < EqPresets.BandCount; i++)
            {
                int idx = i;
                var col = new Grid { Margin = new Thickness(1, 0, 1, 0) };
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
                col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });

                var lblFreq = new TextBlock
                {
                    Text = EqPresets.BandLabels[i],
                    FontSize = 10,
                    Foreground = BrushFreq,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(lblFreq, 0);
                col.Children.Add(lblFreq);

                var slider = new Slider
                {
                    Style = sliderStyle,
                    Value = 0,
                    ToolTip = string.Format("{0} Hz（双击归零）", EqPresets.BandLabels[i])
                };
                slider.ValueChanged += (s, e) => OnBandSliderChanged(idx);
                slider.MouseDoubleClick += (s, e) =>
                {
                    slider.Value = 0;
                    e.Handled = true;
                };
                Grid.SetRow(slider, 1);
                col.Children.Add(slider);
                _sliders[i] = slider;

                var lblVal = new TextBlock
                {
                    Text = "0",
                    FontSize = 9.5,
                    Foreground = BrushZero,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(lblVal, 2);
                col.Children.Add(lblVal);
                _valLabels[i] = lblVal;

                BandsGrid.Children.Add(col);
            }
        }

        private void PopulatePresetCombo()
        {
            var items = new List<string>();
            for (int i = 0; i < EqPresets.All.Count; i++)
            {
                items.Add(EqPresets.All[i].Name);
            }
            items.Add(EqPresets.CustomName);
            CmbPreset.ItemsSource = items;
        }

        public void SyncFromSettings()
        {
            _updatingUi = true;
            try
            {
                ChkEqOn.IsChecked = _settings.EqEnabled;
                var bands = _settings.EqBandsDb ?? new float[EqPresets.BandCount];
                for (int i = 0; i < EqPresets.BandCount; i++)
                {
                    double v = (i < bands.Length) ? Math.Max(-18, Math.Min(18, bands[i])) : 0;
                    _sliders[i].Value = v;
                    UpdateValueLabel(i, v);
                }
                SldPreampDb.Value = Math.Max(-12, Math.Min(12, _settings.EqPreampDb));
                SldStereoWidth.Value = Math.Max(0.5, Math.Min(1.8, _settings.EqStereoWidth));
                TxtPreampDb.Text = string.Format("{0:+0.0;-0.0;0.0} dB", SldPreampDb.Value);
                TxtStereoWidth.Text = string.Format("{0:0}%", SldStereoWidth.Value * 100.0);

                string presetName = EqPresets.FindByName(_settings.EqPresetName) != null
                    ? _settings.EqPresetName
                    : EqPresets.CustomName;
                CmbPreset.SelectedItem = presetName;
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void UpdateValueLabel(int idx, double db)
        {
            var lbl = _valLabels[idx];
            if (Math.Abs(db) < 0.05)
            {
                lbl.Text = "0";
                lbl.Foreground = BrushZero;
            }
            else if (db > 0)
            {
                lbl.Text = string.Format("+{0:0.#}", db);
                lbl.Foreground = BrushPos;
            }
            else
            {
                lbl.Text = string.Format("{0:0.#}", db);
                lbl.Foreground = BrushNeg;
            }
        }

        private void OnBandSliderChanged(int idx)
        {
            if (_updatingUi) return;
            double v = Math.Round(_sliders[idx].Value * 2.0) / 2.0; // 0.5 dB precision
            _settings.EqBandsDb[idx] = (float)v;
            UpdateValueLabel(idx, v);

            if (!string.Equals(_settings.EqPresetName, EqPresets.CustomName, StringComparison.Ordinal))
            {
                _updatingUi = true;
                _settings.EqPresetName = EqPresets.CustomName;
                CmbPreset.SelectedItem = EqPresets.CustomName;
                _updatingUi = false;
            }

            NotifyChanged();
        }

        private void EqEnable_Changed(object sender, RoutedEventArgs e)
        {
            if (_updatingUi) return;
            _settings.EqEnabled = ChkEqOn.IsChecked == true;
            NotifyChanged();
        }

        private void CmbPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingUi) return;
            var name = CmbPreset.SelectedItem as string;
            var preset = EqPresets.FindByName(name);
            if (preset == null) return;

            _updatingUi = true;
            try
            {
                _settings.EqPresetName = preset.Name;
                _settings.EqBandsDb = EqPresets.CloneBands(preset.BandsDb);
                _settings.EqPreampDb = preset.PreampDb;
                _settings.EqStereoWidth = preset.StereoWidth;
                for (int i = 0; i < EqPresets.BandCount; i++)
                {
                    _sliders[i].Value = _settings.EqBandsDb[i];
                    UpdateValueLabel(i, _settings.EqBandsDb[i]);
                }
                SldPreampDb.Value = _settings.EqPreampDb;
                SldStereoWidth.Value = _settings.EqStereoWidth;
                TxtPreampDb.Text = string.Format("{0:+0.0;-0.0;0.0} dB", SldPreampDb.Value);
                TxtStereoWidth.Text = string.Format("{0:0}%", SldStereoWidth.Value * 100.0);

                // Auto-enable EQ when the user picks a non-flat preset
                if (!string.Equals(preset.Name, EqPresets.All[0].Name, StringComparison.Ordinal) && !_settings.EqEnabled)
                {
                    _settings.EqEnabled = true;
                    ChkEqOn.IsChecked = true;
                }
            }
            finally
            {
                _updatingUi = false;
            }
            NotifyChanged();
        }

        private void GlobalEqControl_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingUi || _settings == null || SldPreampDb == null || SldStereoWidth == null) return;
            _settings.EqPreampDb = (float)Math.Round(SldPreampDb.Value, 1);
            _settings.EqStereoWidth = (float)Math.Round(SldStereoWidth.Value, 2);
            if (TxtPreampDb != null) TxtPreampDb.Text = string.Format("{0:+0.0;-0.0;0.0} dB", _settings.EqPreampDb);
            if (TxtStereoWidth != null) TxtStereoWidth.Text = string.Format("{0:0}%", _settings.EqStereoWidth * 100.0);
            NotifyChanged();
        }

        private void BtnResetFlat_Click(object sender, RoutedEventArgs e)
        {
            CmbPreset.SelectedItem = EqPresets.All[0].Name;
        }

        private void NotifyChanged()
        {
            if (_onChanged != null) _onChanged();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                Hide();
            }
        }
    }
}
