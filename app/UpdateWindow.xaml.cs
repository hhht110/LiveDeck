using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LiveDeck
{
    public partial class UpdateWindow : Window
    {
        private readonly Action<bool> _onAutoCheckChanged;
        private readonly Func<bool> _isMixerRunning;
        private readonly Action<UpdateReleaseInfo> _onReleaseInfoUpdated;
        private readonly Action _requestGracefulExit;

        private UpdateReleaseInfo _info;
        private CancellationTokenSource _cts;
        private bool _isBusy;
        private bool _isDownloading;
        private bool _isClosingForUpdate;

        public UpdateWindow(
            UpdateReleaseInfo initialInfo,
            bool autoCheckEnabled,
            Action<bool> onAutoCheckChanged,
            Func<bool> isMixerRunning,
            Action<UpdateReleaseInfo> onReleaseInfoUpdated,
            Action requestGracefulExit)
        {
            InitializeComponent();
            _info = initialInfo;
            _onAutoCheckChanged = onAutoCheckChanged;
            _isMixerRunning = isMixerRunning;
            _onReleaseInfoUpdated = onReleaseInfoUpdated;
            _requestGracefulExit = requestGracefulExit;

            TxtCurrentVersion.Text = "当前 " + UpdateService.GetCurrentVersionDisplay();
            ChkAutoCheck.IsChecked = autoCheckEnabled;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_info != null)
            {
                ApplyInfo(_info);
            }
            else
            {
                await RunCheckAsync();
            }
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && !_isClosingForUpdate)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_cts != null && !_isClosingForUpdate)
            {
                try { _cts.Cancel(); } catch { }
            }
        }

        private void ChkAutoCheck_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            _onAutoCheckChanged?.Invoke(ChkAutoCheck.IsChecked == true);
        }

        private void BtnOpenGitHub_Click(object sender, RoutedEventArgs e)
        {
            string url = (_info != null && UpdateService.IsTrustedReleasePageUrl(_info.ReleaseUrl))
                ? _info.ReleaseUrl
                : UpdateService.ReleasesPageUrl;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private async void BtnRecheckOrCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_isDownloading)
            {
                try { _cts?.Cancel(); } catch { }
                return;
            }
            await RunCheckAsync();
        }

        private async Task RunCheckAsync()
        {
            if (_isBusy) return;
            _isBusy = true;
            _isDownloading = false;

            if (_cts != null) { _cts.Dispose(); _cts = null; }
            _cts = new CancellationTokenSource();

            StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            HeaderDot.Background = new SolidColorBrush(Color.FromRgb(0x38, 0xBD, 0xF8));
            TxtHeadline.Text = "正在检查最新版本...";
            TxtSubline.Text = "更新源：update.tiaoyin.cc.cd（失败自动回退 GitHub 官方）";
            TxtNotes.Text = "正在获取版本信息，请稍候...";
            ShaRow.Visibility = Visibility.Collapsed;
            ProgressPanel.Visibility = Visibility.Collapsed;
            BtnUpdateNow.Visibility = Visibility.Collapsed;
            BtnRecheckOrCancel.IsEnabled = false;
            BtnRecheckOrCancel.Content = "检查中...";

            try
            {
                var info = await UpdateService.CheckForUpdateAsync(_cts.Token);
                _info = info;
                _onReleaseInfoUpdated?.Invoke(info);
                ApplyInfo(info);
            }
            catch (OperationCanceledException)
            {
                TxtHeadline.Text = "已取消检查";
            }
            catch (Exception ex)
            {
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
                HeaderDot.Background = new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
                TxtHeadline.Text = "检查更新失败";
                TxtSubline.Text = "请检查网络后重试，或点击「GitHub 页面」手动查看";
                TxtNotes.Text = ex.Message;
                ShaRow.Visibility = Visibility.Collapsed;
                BtnUpdateNow.Visibility = Visibility.Collapsed;
            }
            finally
            {
                _isBusy = false;
                BtnRecheckOrCancel.IsEnabled = true;
                BtnRecheckOrCancel.Content = "重新检查";
            }
        }

        private void ApplyInfo(UpdateReleaseInfo info)
        {
            string dateText = UpdateService.FormatPublishedDate(info.PublishedAt);
            string sizeText = UpdateService.FormatSizeMb(info.Size);

            if (info.HasUpdate)
            {
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                HeaderDot.Background = new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B));
                TxtHeadline.Text = "发现新版本 " + info.VersionText;
                TxtSubline.Text = "更新源：" + info.SourceDisplay
                    + (info.Size > 0 ? (" · 大小：" + sizeText) : "")
                    + (!string.IsNullOrEmpty(dateText) ? (" · 发布于 " + dateText) : "");
                BtnUpdateNow.Visibility = info.HasValidSha256 ? Visibility.Visible : Visibility.Collapsed;
                BtnUpdateNow.IsEnabled = true;
                BtnUpdateNow.Content = "立即下载并更新";
            }
            else
            {
                StatusDot.Fill = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
                HeaderDot.Background = new SolidColorBrush(Color.FromRgb(0x22, 0xC5, 0x5E));
                TxtHeadline.Text = "当前已是最新版本 (" + info.VersionText + ")";
                TxtSubline.Text = "更新源：" + info.SourceDisplay
                    + (info.Size > 0 ? (" · 大小：" + sizeText) : "")
                    + (!string.IsNullOrEmpty(dateText) ? (" · 发布于 " + dateText) : "");
                BtnUpdateNow.Visibility = Visibility.Collapsed;
            }

            string formattedNotes = UpdateService.FormatMarkdownNotesForDisplay(info.Notes);
            TxtNotes.Text = string.IsNullOrWhiteSpace(formattedNotes)
                ? (info.HasUpdate ? "该版本未附带更新说明，可点击「GitHub 页面」查看详情。" : "当前版本与线上最新发布一致。")
                : formattedNotes;

            if (info.HasValidSha256)
            {
                TxtSha256.Text = "SHA-256: " + info.Sha256;
                ShaRow.Visibility = Visibility.Visible;
            }
            else if (info.HasUpdate)
            {
                TxtSha256.Text = "提示：未检测到 SHA-256 校验值，请点击「GitHub 页面」手动下载。";
                ShaRow.Visibility = Visibility.Visible;
            }
            else
            {
                ShaRow.Visibility = Visibility.Collapsed;
            }
        }

        private async void BtnUpdateNow_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy || _info == null || !_info.HasUpdate || !_info.HasValidSha256) return;

            bool running = _isMixerRunning != null && _isMixerRunning();
            if (running)
            {
                bool ok = DarkDialog.Confirm(
                    this,
                    "确认立即更新？",
                    "调音台当前正在运行中。\n\n下载并校验完成后，软件会自动停止混音、封包保存当前录音并恢复原默认麦克风，然后替换程序并重启新版 " + _info.VersionText + "。\n\n建议在停播或休息间隙进行更新。",
                    "继续下载并更新",
                    "稍后再说",
                    isDanger: false);
                if (!ok) return;
            }

            _isBusy = true;
            _isDownloading = true;
            if (_cts != null) { _cts.Dispose(); _cts = null; }
            _cts = new CancellationTokenSource();

            BtnUpdateNow.IsEnabled = false;
            BtnUpdateNow.Content = "下载中...";
            BtnRecheckOrCancel.Content = "取消下载";
            ProgressPanel.Visibility = Visibility.Visible;
            ProgressFill.Width = 0;
            TxtProgressStage.Text = "准备下载...";
            TxtProgressDetail.Text = "0%";

            var progress = new Progress<UpdateDownloadProgress>(p =>
            {
                double trackW = ProgressTrackBorder != null && ProgressTrackBorder.ActualWidth > 4.0
                    ? Math.Max(0.0, ProgressTrackBorder.ActualWidth - 2.0)
                    : Math.Max(120.0, ActualWidth - 62.0);
                TxtProgressStage.Text = p.StageText ?? "下载中...";
                if (p.TotalBytes > 0)
                {
                    string dlMb = (p.BytesReceived / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture);
                    string totMb = (p.TotalBytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture);
                    TxtProgressDetail.Text = dlMb + " / " + totMb + " MB  (" + p.Percent.ToString("0", CultureInfo.InvariantCulture) + "%)";
                    ProgressFill.Width = Math.Max(0, Math.Min(trackW, trackW * (p.Percent / 100.0)));
                }
                else
                {
                    string dlMb = (p.BytesReceived / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture);
                    TxtProgressDetail.Text = dlMb + " MB";
                }
            });

            try
            {
                string stagedPath = await UpdateService.DownloadAndVerifyAsync(_info, progress, _cts.Token);

                double finalTrackW = ProgressTrackBorder != null && ProgressTrackBorder.ActualWidth > 4.0
                    ? Math.Max(0.0, ProgressTrackBorder.ActualWidth - 2.0)
                    : Math.Max(120.0, ActualWidth - 62.0);
                TxtProgressStage.Text = "校验通过，正在准备无缝替换并重启...";
                TxtProgressDetail.Text = "100%";
                ProgressFill.Width = finalTrackW;

                string err;
                if (!UpdateService.LaunchSelfReplaceScript(stagedPath, out err))
                {
                    throw new InvalidOperationException("启动替换脚本失败：" + (err ?? "未知错误"));
                }

                _isClosingForUpdate = true;
                _requestGracefulExit?.Invoke();
                try { if (IsLoaded) Close(); } catch { }
            }
            catch (OperationCanceledException)
            {
                TxtProgressStage.Text = "已取消下载";
                TxtProgressDetail.Text = "";
                ProgressFill.Width = 0;
                BtnUpdateNow.IsEnabled = true;
                BtnUpdateNow.Content = "立即下载并更新";
            }
            catch (Exception ex)
            {
                TxtProgressStage.Text = "更新未完成";
                TxtProgressDetail.Text = "";
                ProgressFill.Width = 0;
                BtnUpdateNow.IsEnabled = true;
                BtnUpdateNow.Content = "重试更新";
                DarkDialog.Info(this, "在线更新失败", ex.Message, "知道了", isWarning: true);
            }
            finally
            {
                _isBusy = false;
                _isDownloading = false;
                BtnRecheckOrCancel.Content = "重新检查";
            }
        }
    }
}
