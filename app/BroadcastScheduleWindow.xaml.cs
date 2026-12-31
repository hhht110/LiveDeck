using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace LiveDeck
{
    public partial class BroadcastScheduleWindow : Window
    {
        private readonly AppSettings _settings;
        private readonly Action<int> _auditionHourCallback;
        private readonly Action _simulateFullFlowCallback;
        private readonly Action<string> _auditionBumperCallback;
        private readonly DispatcherTimer _clockTimer;

        private string _draftBumperPath = string.Empty;
        private readonly List<int> _orderedSlots = new List<int>();
        private readonly HashSet<int> _checkedSlots = new HashSet<int>();
        private List<string> _folderTracks = new List<string>();
        private string _draftFolderPath = string.Empty;

        private static readonly SolidColorBrush BrushReadyBg = Freeze(Color.FromRgb(236, 253, 245));
        private static readonly SolidColorBrush BrushReadyBorder = Freeze(Color.FromRgb(134, 239, 172));
        private static readonly SolidColorBrush BrushReadyFg = Freeze(Color.FromRgb(22, 101, 52));
        private static readonly SolidColorBrush BrushCustomBg = Freeze(Color.FromRgb(239, 246, 255));
        private static readonly SolidColorBrush BrushCustomBorder = Freeze(Color.FromRgb(96, 165, 250));
        private static readonly SolidColorBrush BrushCustomFg = Freeze(Color.FromRgb(29, 78, 216));
        private static readonly SolidColorBrush BrushNextBg = Freeze(Color.FromRgb(254, 243, 199));
        private static readonly SolidColorBrush BrushNextBorder = Freeze(Color.FromRgb(245, 158, 11));
        private static readonly SolidColorBrush BrushNextFg = Freeze(Color.FromRgb(146, 64, 14));
        private static readonly SolidColorBrush BrushBankAllBg = Freeze(Color.FromRgb(22, 101, 52));
        private static readonly SolidColorBrush BrushBankAllBorder = Freeze(Color.FromRgb(34, 197, 94));
        private static readonly SolidColorBrush BrushBankAllFg = Freeze(Color.FromRgb(220, 252, 231));
        private static readonly SolidColorBrush BrushSlotRowBg = Freeze(Color.FromRgb(255, 255, 255));
        private static readonly SolidColorBrush BrushSlotRowBorder = Freeze(Color.FromRgb(220, 227, 237));
        private static readonly SolidColorBrush BrushSlotFirstBg = Freeze(Color.FromRgb(240, 253, 244));
        private static readonly SolidColorBrush BrushSlotFirstBorder = Freeze(Color.FromRgb(134, 239, 172));
        private static readonly SolidColorBrush BrushSlotDimBg = Freeze(Color.FromRgb(241, 245, 249));
        private static readonly SolidColorBrush BrushBadgeIdleBg = Freeze(Color.FromRgb(226, 232, 240));
        private static readonly SolidColorBrush BrushBadgeIdleFg = Freeze(Color.FromRgb(51, 65, 85));
        private static readonly SolidColorBrush BrushBadgeFirstBg = Freeze(Color.FromRgb(22, 163, 74));
        private static readonly SolidColorBrush BrushTextDark = Freeze(Color.FromRgb(15, 23, 42));
        private static readonly SolidColorBrush BrushTextMuted = Freeze(Color.FromRgb(100, 116, 139));

        private static SolidColorBrush Freeze(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public BroadcastScheduleWindow(AppSettings settings, Action<int> auditionHourCallback, Action simulateFullFlowCallback, Action<string> auditionBumperCallback = null)
        {
            InitializeComponent();
            _settings = settings;
            _auditionHourCallback = auditionHourCallback;
            _simulateFullFlowCallback = simulateFullFlowCallback;
            _auditionBumperCallback = auditionBumperCallback;

            LoadFromSettings();
            RefreshTimeSignalBankUi();
            RebuildSlotQueueUi();
            RefreshFolderPreviewUi();

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _clockTimer.Tick += (s, e) => UpdateLiveClockPill();
            _clockTimer.Start();
            UpdateLiveClockPill();
            Closed += (s, e) => _clockTimer.Stop();
        }

        private void UpdateLiveClockPill()
        {
            DateTime now = DateTime.Now;
            TxtLiveClockPill.Text = string.Format("紧跟顶栏大时钟 · {0:HH:mm:ss}", now);
            int nextHour = (now.Hour + 1) % 24;
            BtnAuditionNextHour.Content = string.Format("试听 {0:00}点整", nextHour);
        }

        private void LoadFromSettings()
        {
            ChkAutoEnabled.IsChecked = _settings.BroadcastAutoEnabled;
            UpdateSaveButtonLabel();
            ChkPreAlert.IsChecked = _settings.BroadcastPreAlertEnabled;

            _draftBumperPath = _settings.BroadcastBumperPath ?? string.Empty;
            RefreshBumperUi();

            SldGapSec.Value = Math.Max(0.0, Math.Min(5.0, _settings.BroadcastGapSeconds));
            TxtGapSec.Text = string.Format("{0:0.0} 秒", SldGapSec.Value);
            SldFadeInSec.Value = Math.Max(0.5, Math.Min(4.0, _settings.BroadcastFadeInSeconds));
            TxtFadeInSec.Text = string.Format("{0:0.0} 秒", SldFadeInSec.Value);

            ChkLoopPlaylist.IsChecked = _settings.BroadcastPlaylistLoop;
            RbOrderSeq.IsChecked = !_settings.BroadcastPlaylistShuffle;
            RbOrderShuffle.IsChecked = _settings.BroadcastPlaylistShuffle;

            // Build ordered slot list: existing saved queue first, then remaining loaded slots
            _orderedSlots.Clear();
            _checkedSlots.Clear();
            if (_settings.BroadcastSlotQueue != null)
            {
                foreach (int idx in _settings.BroadcastSlotQueue)
                {
                    if (idx >= 0 && idx < _settings.SongSlots.Count &&
                        !string.IsNullOrEmpty(_settings.SongSlots[idx].FilePath) &&
                        !_orderedSlots.Contains(idx))
                    {
                        _orderedSlots.Add(idx);
                        _checkedSlots.Add(idx);
                    }
                }
            }
            for (int i = 0; i < _settings.SongSlots.Count; i++)
            {
                if (!string.IsNullOrEmpty(_settings.SongSlots[i].FilePath) && !_orderedSlots.Contains(i))
                {
                    _orderedSlots.Add(i);
                }
            }

            _draftFolderPath = _settings.BroadcastFolderPath ?? string.Empty;
            _folderTracks = TimeSignalGenerator.ScanFolderTracks(_draftFolderPath);

            if (_settings.BroadcastPlaylistSource == 1) RbSourceFolder.IsChecked = true;
            else RbSourceSlots.IsChecked = true;
            UpdateSourceTabVisibility();
        }

        private void ApplyToSettings()
        {
            _settings.BroadcastAutoEnabled = ChkAutoEnabled.IsChecked == true;
            _settings.BroadcastPrependPipsToCustom = true;
            _settings.BroadcastPreAlertEnabled = ChkPreAlert.IsChecked == true;
            _settings.BroadcastAdvanceSeconds = TimeSignalGenerator.FixedPipsAdvanceSeconds;
            _settings.BroadcastBumperPath = _draftBumperPath ?? string.Empty;
            _settings.BroadcastGapSeconds = Math.Round(SldGapSec.Value, 1);
            _settings.BroadcastFadeInSeconds = Math.Round(SldFadeInSec.Value, 1);
            _settings.BroadcastPlaylistSource = (RbSourceFolder.IsChecked == true) ? 1 : 0;
            _settings.BroadcastPlaylistLoop = ChkLoopPlaylist.IsChecked == true;
            _settings.BroadcastPlaylistShuffle = (RbOrderShuffle.IsChecked == true);
            _settings.BroadcastFolderPath = _draftFolderPath ?? string.Empty;
            _settings.BroadcastSlotQueue = _orderedSlots.Where(idx => _checkedSlots.Contains(idx)).ToList();
        }

        private void RefreshBumperUi()
        {
            bool hasFile = !string.IsNullOrWhiteSpace(_draftBumperPath) && File.Exists(_draftBumperPath);
            if (!string.IsNullOrWhiteSpace(_draftBumperPath) && !hasFile)
            {
                TxtBumperPath.Text = "⚠ 文件已移动或不存在：" + Path.GetFileName(_draftBumperPath);
                TxtBumperPath.Foreground = BrushNextFg;
            }
            else if (hasFile)
            {
                TxtBumperPath.Text = string.Format("{0}  （{1}）", Path.GetFileName(_draftBumperPath), _draftBumperPath);
                TxtBumperPath.Foreground = BrushTextDark;
            }
            else
            {
                TxtBumperPath.Text = "未设置（报完语音后直接留白切歌，可随时添加/更换）";
                TxtBumperPath.Foreground = BrushTextMuted;
            }
            BtnAuditionBumper.IsEnabled = hasFile;
            BtnAuditionBumper.Opacity = hasFile ? 1.0 : 0.45;
            BtnClearBumper.IsEnabled = !string.IsNullOrWhiteSpace(_draftBumperPath);
            BtnClearBumper.Opacity = BtnClearBumper.IsEnabled ? 1.0 : 0.45;
        }

        private void RefreshTimeSignalBankUi()
        {
            bool[] perHour;
            int ready = TimeSignalGenerator.CountReadyCustomFiles(out perHour);
            int nextHour = (DateTime.Now.Hour + 1) % 24;

            BankStatusPill.Background = BrushBankAllBg;
            BankStatusPill.BorderBrush = BrushBankAllBorder;
            TxtBankReady.Foreground = BrushBankAllFg;
            if (ready >= 24)
            {
                TxtBankReady.Text = "24/24 全部自定";
            }
            else if (ready > 0)
            {
                TxtBankReady.Text = string.Format("24/24 · 已改 {0}", ready);
            }
            else
            {
                TxtBankReady.Text = "24/24 默认就绪";
            }

            GridHourChips.Children.Clear();
            for (int h = 0; h < 24; h++)
            {
                int hourVal = h;
                bool isCustom = perHour[h];
                bool isNext = (h == nextHour);

                string chipLabel = isNext
                    ? (isCustom ? string.Format("{0:00}点*●", h) : string.Format("{0:00}点 ●", h))
                    : (isCustom ? string.Format("{0:00}点 · 改", h) : string.Format("{0:00}点", h));

                var btn = new Button
                {
                    Margin = new Thickness(2),
                    Height = 25,
                    Cursor = Cursors.Hand,
                    FocusVisualStyle = null,
                    Content = chipLabel,
                    FontSize = 10.5,
                    FontWeight = isNext || isCustom ? FontWeights.Bold : FontWeights.SemiBold,
                    Background = isNext ? BrushNextBg : (isCustom ? BrushCustomBg : BrushReadyBg),
                    BorderBrush = isNext ? BrushNextBorder : (isCustom ? BrushCustomBorder : BrushReadyBorder),
                    Foreground = isNext ? BrushNextFg : (isCustom ? BrushCustomFg : BrushReadyFg),
                    BorderThickness = new Thickness(1),
                    ToolTip = isCustom
                        ? string.Format("已替换为自定义 {0:00}点 语音 · 左键试听，右键可再次更换或恢复默认内置语音", h)
                        : string.Format("默认内置 {0:00}点 语音已就绪 · 左键试听（六声嘀+默认语音），右键可随时替换自定义音频", h)
                };
                var menu = new ContextMenu();
                var miImport = new MenuItem
                {
                    Header = string.Format("替换 {0:00}点 自定义语音...", h)
                };
                miImport.Click += (s, e) => ImportCustomHourAudio(hourVal);
                menu.Items.Add(miImport);

                var miAudition = new MenuItem
                {
                    Header = string.Format("试听 {0:00}点（六声嘀 + {1}）", h, isCustom ? "自定义语音" : "默认内置语音")
                };
                miAudition.Click += (s, e) =>
                {
                    if (_auditionHourCallback != null) _auditionHourCallback(hourVal);
                };
                menu.Items.Add(miAudition);

                if (h == 0)
                {
                    menu.Items.Add(new Separator());
                    var miUse24 = new MenuItem
                    {
                        Header = "午夜 00点 改用内置「二十四点整」语音"
                    };
                    miUse24.Click += (s, e) =>
                    {
                        if (TimeSignalGenerator.InstallBuiltInMidnight24Override())
                        {
                            RefreshTimeSignalBankUi();
                        }
                        else
                        {
                            DarkDialog.Info(this, "切换失败", "未能写入内置「二十四点整」语音文件。", "知道了", isWarning: true);
                        }
                    };
                    menu.Items.Add(miUse24);
                }

                if (isCustom)
                {
                    menu.Items.Add(new Separator());
                    var miClear = new MenuItem
                    {
                        Header = string.Format("恢复 {0:00}点 为默认内置语音", h)
                    };
                    miClear.Click += (s, e) => ClearCustomHourAudio(hourVal);
                    menu.Items.Add(miClear);
                }
                btn.ContextMenu = menu;

                var tmpl = new ControlTemplate(typeof(Button));
                var bd = new FrameworkElementFactory(typeof(Border));
                bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
                bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
                bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
                var cp = new FrameworkElementFactory(typeof(ContentPresenter));
                cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                bd.AppendChild(cp);
                tmpl.VisualTree = bd;
                btn.Template = tmpl;

                btn.Click += (s, e) =>
                {
                    if (_auditionHourCallback != null) _auditionHourCallback(hourVal);
                };
                GridHourChips.Children.Add(btn);
            }
        }

        private void ImportCustomHourAudio(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = string.Format("导入 {0:00}点 整点报时语音（如「现在是北京时间 {0} 点整」）", hour),
                Filter = "音频文件|*.mp3;*.wav;*.m4a;*.flac|所有文件|*.*"
            };
            if (dlg.ShowDialog(this) != true || string.IsNullOrEmpty(dlg.FileName)) return;

            try
            {
                string dir = TimeSignalGenerator.EnsureTimeSignalsDirectory();
                string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                if (ext != ".mp3" && ext != ".wav" && ext != ".m4a" && ext != ".flac")
                {
                    DarkDialog.Info(this, "格式不支持", "整点报时语音仅支持 MP3 / WAV / M4A / FLAC 格式。", "知道了", isWarning: true);
                    return;
                }
                string[] exts = { ".mp3", ".wav", ".m4a", ".flac" };
                string h2 = hour.ToString("00");
                string h1 = hour.ToString();
                foreach (var oldExt in exts)
                {
                    string p2 = Path.Combine(dir, h2 + oldExt);
                    if (File.Exists(p2)) File.Delete(p2);
                    if (h1 != h2)
                    {
                        string p1 = Path.Combine(dir, h1 + oldExt);
                        if (File.Exists(p1)) File.Delete(p1);
                    }
                }
                string dst = Path.Combine(dir, h2 + ext);
                File.Copy(dlg.FileName, dst, overwrite: true);
                RefreshTimeSignalBankUi();
            }
            catch (Exception ex)
            {
                DarkDialog.Info(this, "导入失败", "无法复制该音频文件：\n" + ex.Message, "知道了", isWarning: true);
            }
        }

        private void ClearCustomHourAudio(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            bool confirm = DarkDialog.Confirm(
                this,
                "恢复默认内置语音",
                string.Format("确定清除 {0:00}点 的自定义报时语音吗？\n\n清除后 {0:00}点 将自动恢复为软件默认内置报时语音。", hour),
                "确认恢复", "取消", isDanger: false);
            if (!confirm) return;
            try
            {
                string dir = TimeSignalGenerator.GetTimeSignalsDirectory();
                if (Directory.Exists(dir))
                {
                    string[] exts = { ".mp3", ".wav", ".m4a", ".flac" };
                    string h2 = hour.ToString("00");
                    string h1 = hour.ToString();
                    foreach (var oldExt in exts)
                    {
                        string p2 = Path.Combine(dir, h2 + oldExt);
                        if (File.Exists(p2)) File.Delete(p2);
                        if (h1 != h2)
                        {
                            string p1 = Path.Combine(dir, h1 + oldExt);
                            if (File.Exists(p1)) File.Delete(p1);
                        }
                    }
                }
                RefreshTimeSignalBankUi();
            }
            catch (Exception ex)
            {
                DarkDialog.Info(this, "清除失败", "无法删除该音频文件：\n" + ex.Message, "知道了", isWarning: true);
            }
        }

        private void RebuildSlotQueueUi()
        {
            ListSlotQueue.Children.Clear();
            if (_orderedSlots.Count == 0)
            {
                ListSlotQueue.Children.Add(new TextBlock
                {
                    Text = "当前歌槽暂无已载入的歌曲，请先在主界面「+ 添加」歌曲，或切换为「方式 B · 从本地文件夹选歌」。",
                    FontSize = 11.5,
                    Foreground = BrushTextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 22, 0, 22)
                });
                return;
            }

            // Sort checked items first in preserved order, then unchecked items
            var displayOrder = new List<int>();
            foreach (int i in _orderedSlots)
            {
                if (_checkedSlots.Contains(i)) displayOrder.Add(i);
            }
            foreach (int i in _orderedSlots)
            {
                if (!_checkedSlots.Contains(i)) displayOrder.Add(i);
            }
            _orderedSlots.Clear();
            _orderedSlots.AddRange(displayOrder);

            int checkedSeq = 0;
            for (int pos = 0; pos < _orderedSlots.Count; pos++)
            {
                int slotIdx = _orderedSlots[pos];
                int curPos = pos;
                var slot = _settings.SongSlots[slotIdx];
                bool isChecked = _checkedSlots.Contains(slotIdx);
                bool isFirst = isChecked && (checkedSeq == 0);
                if (isChecked) checkedSeq++;

                var row = new Border
                {
                    Background = isFirst ? BrushSlotFirstBg : (isChecked ? BrushSlotRowBg : BrushSlotDimBg),
                    BorderBrush = isFirst ? BrushSlotFirstBorder : BrushSlotRowBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(9, 5.5, 9, 5.5),
                    Margin = new Thickness(0, 0, 0, 5),
                    Opacity = isChecked ? 1.0 : 0.72
                };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var chk = new CheckBox
                {
                    IsChecked = isChecked,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0),
                    FocusVisualStyle = null,
                    Cursor = Cursors.Hand
                };
                chk.Click += (s, e) =>
                {
                    if (chk.IsChecked == true) _checkedSlots.Add(slotIdx);
                    else _checkedSlots.Remove(slotIdx);
                    RebuildSlotQueueUi();
                };
                Grid.SetColumn(chk, 0);
                g.Children.Add(chk);

                var badge = new Border
                {
                    Background = isFirst ? BrushBadgeFirstBg : BrushBadgeIdleBg,
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    Margin = new Thickness(0, 0, 8, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                badge.Child = new TextBlock
                {
                    Text = string.Format("{0:00}", slotIdx + 1),
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = isFirst ? Brushes.White : BrushBadgeIdleFg
                };
                Grid.SetColumn(badge, 1);
                g.Children.Add(badge);

                string titleText = isChecked
                    ? (isFirst ? slot.DisplayName + "  （报完首播）" : slot.DisplayName)
                    : (slot.DisplayName + "  （未加入节目单，保留手动热键）");
                var title = new TextBlock
                {
                    Text = titleText,
                    FontSize = 12,
                    FontWeight = isFirst ? FontWeights.Bold : (isChecked ? FontWeights.SemiBold : FontWeights.Normal),
                    Foreground = isChecked ? BrushTextDark : BrushTextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(title, 2);
                g.Children.Add(title);

                var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                int durMs = slot.DurationMs;
                right.Children.Add(new TextBlock
                {
                    Text = durMs > 0 ? FormatMs(durMs) : "--:--",
                    FontSize = 11,
                    Foreground = BrushTextMuted,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 8, 0)
                });
                if (isChecked)
                {
                    var btnUp = new Button
                    {
                        Content = "↑",
                        Style = (Style)FindResource("TactileGrayButton"),
                        Width = 24, Height = 22, Padding = new Thickness(0), FontSize = 11,
                        Margin = new Thickness(0, 0, 4, 0),
                        IsEnabled = curPos > 0
                    };
                    btnUp.Click += (s, e) =>
                    {
                        int tmp = _orderedSlots[curPos - 1];
                        _orderedSlots[curPos - 1] = _orderedSlots[curPos];
                        _orderedSlots[curPos] = tmp;
                        RebuildSlotQueueUi();
                    };
                    var btnDn = new Button
                    {
                        Content = "↓",
                        Style = (Style)FindResource("TactileGrayButton"),
                        Width = 24, Height = 22, Padding = new Thickness(0), FontSize = 11,
                        IsEnabled = curPos < _orderedSlots.Count - 1 && _checkedSlots.Contains(_orderedSlots[curPos + 1])
                    };
                    btnDn.Click += (s, e) =>
                    {
                        int tmp = _orderedSlots[curPos + 1];
                        _orderedSlots[curPos + 1] = _orderedSlots[curPos];
                        _orderedSlots[curPos] = tmp;
                        RebuildSlotQueueUi();
                    };
                    right.Children.Add(btnUp);
                    right.Children.Add(btnDn);
                }
                Grid.SetColumn(right, 3);
                g.Children.Add(right);

                row.Child = g;
                ListSlotQueue.Children.Add(row);
            }
        }

        private void RefreshFolderPreviewUi()
        {
            TxtFolderPath.Text = string.IsNullOrEmpty(_draftFolderPath) ? "尚未选择本地文件夹..." : _draftFolderPath;
            ListFolderTracks.Children.Clear();

            if (string.IsNullOrEmpty(_draftFolderPath))
            {
                TxtFolderScanCount.Text = "请选择包含 MP3 / WAV / FLAC / M4A 音频的文件夹（完全不占右侧歌槽快捷键）";
                return;
            }
            if (!Directory.Exists(_draftFolderPath))
            {
                TxtFolderScanCount.Text = "⚠ 该文件夹当前不存在或已被移动，请重新选择";
                return;
            }

            TxtFolderScanCount.Text = string.Format("✓ 已自动扫描 {0} 首音频（MP3 / WAV / FLAC / M4A）· 不占主歌槽快捷键", _folderTracks.Count);
            int showCount = Math.Min(30, _folderTracks.Count);
            for (int i = 0; i < showCount; i++)
            {
                var row = new Border
                {
                    Background = BrushSlotRowBg,
                    BorderBrush = BrushSlotRowBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 4.5, 8, 4.5),
                    Margin = new Thickness(0, 0, 0, 3.5)
                };
                row.Child = new TextBlock
                {
                    Text = string.Format("{0:00}. {1}", i + 1, Path.GetFileName(_folderTracks[i])),
                    FontSize = 11.5,
                    Foreground = BrushTextDark,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                ListFolderTracks.Children.Add(row);
            }
            if (_folderTracks.Count > showCount)
            {
                ListFolderTracks.Children.Add(new TextBlock
                {
                    Text = string.Format("… 其余 {0} 首将自动按顺序/随机连播", _folderTracks.Count - showCount),
                    FontSize = 11,
                    Foreground = BrushTextMuted,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 2)
                });
            }
        }

        private void UpdateSourceTabVisibility()
        {
            if (PanelSourceSlots == null || PanelSourceFolder == null) return;
            bool isFolder = (RbSourceFolder.IsChecked == true);
            PanelSourceSlots.Visibility = isFolder ? Visibility.Collapsed : Visibility.Visible;
            PanelSourceFolder.Visibility = isFolder ? Visibility.Visible : Visibility.Collapsed;
            PanelSlotQuickActions.Visibility = isFolder ? Visibility.Collapsed : Visibility.Visible;
        }

        private static string FormatMs(int ms)
        {
            if (ms < 0) ms = 0;
            int totalSec = ms / 1000;
            return string.Format("{0:00}:{1:00}", totalSec / 60, totalSec % 60);
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                DialogResult = false;
                Close();
            }
        }

        private void BtnPickBumper_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择报后可选片花 / 频道台呼音频",
                Filter = "音频文件|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.ogg|所有文件|*.*"
            };
            if (!string.IsNullOrWhiteSpace(_draftBumperPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(_draftBumperPath);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                }
                catch { }
            }
            if (dlg.ShowDialog(this) == true && !string.IsNullOrEmpty(dlg.FileName))
            {
                _draftBumperPath = dlg.FileName;
                RefreshBumperUi();
            }
        }

        private void BtnAuditionBumper_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_draftBumperPath) || !File.Exists(_draftBumperPath)) return;
            if (_auditionBumperCallback != null) _auditionBumperCallback(_draftBumperPath);
        }

        private void BtnClearBumper_Click(object sender, RoutedEventArgs e)
        {
            _draftBumperPath = string.Empty;
            RefreshBumperUi();
        }

        private void SldGapSec_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TxtGapSec != null) TxtGapSec.Text = string.Format("{0:0.0} 秒", e.NewValue);
        }

        private void SldFadeInSec_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (TxtFadeInSec != null) TxtFadeInSec.Text = string.Format("{0:0.0} 秒", e.NewValue);
        }

        private void BtnRefreshBank_Click(object sender, RoutedEventArgs e)
        {
            RefreshTimeSignalBankUi();
        }

        private void BtnOpenBankFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string dir = TimeSignalGenerator.EnsureTimeSignalsDirectory();
                if (!Directory.Exists(dir)) return;
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = false });
            }
            catch { }
        }

        private void BtnAuditionNextHour_Click(object sender, RoutedEventArgs e)
        {
            int nextHour = (DateTime.Now.Hour + 1) % 24;
            if (_auditionHourCallback != null) _auditionHourCallback(nextHour);
        }

        private void SourceRadio_Changed(object sender, RoutedEventArgs e)
        {
            UpdateSourceTabVisibility();
        }

        private void BtnSelectAllSlots_Click(object sender, RoutedEventArgs e)
        {
            foreach (int i in _orderedSlots) _checkedSlots.Add(i);
            RebuildSlotQueueUi();
        }

        private void BtnClearSlotQueue_Click(object sender, RoutedEventArgs e)
        {
            _checkedSlots.Clear();
            RebuildSlotQueueUi();
        }

        private void BtnPickFolder_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "选择节目单连播歌库文件夹（自动扫描 MP3 / WAV / FLAC / M4A）";
                if (!string.IsNullOrEmpty(_draftFolderPath) && Directory.Exists(_draftFolderPath))
                    dlg.SelectedPath = _draftFolderPath;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                {
                    _draftFolderPath = dlg.SelectedPath;
                    _folderTracks = TimeSignalGenerator.ScanFolderTracks(_draftFolderPath);
                    RefreshFolderPreviewUi();
                }
            }
        }

        private void BtnSimulateFull_Click(object sender, RoutedEventArgs e)
        {
            ApplyToSettings();
            _settings.Save();
            DialogResult = true;
            Close();
            if (_simulateFullFlowCallback != null) _simulateFullFlowCallback();
        }

        private void UpdateSaveButtonLabel()
        {
            if (BtnSave == null) return;
            BtnSave.Content = (ChkAutoEnabled.IsChecked == true) ? "保存并启用" : "保存（未开启）";
        }

        private void ChkAutoEnabled_Changed(object sender, RoutedEventArgs e)
        {
            UpdateSaveButtonLabel();
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            ApplyToSettings();
            _settings.Save();
            DialogResult = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
