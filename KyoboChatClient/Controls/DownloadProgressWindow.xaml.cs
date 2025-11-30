using System.Diagnostics;
using System.Windows;

namespace KyoboChatClient
{
    public partial class DownloadProgressWindow : Window
    {
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private readonly long _totalBytes;

        public DownloadProgressWindow(long totalBytes)
        {
            InitializeComponent();
            TxtFileName.Text = "다운로드 준비 중...";
            _totalBytes = totalBytes > 0 ? totalBytes : 1;
            _stopwatch.Start();
        }

        public void ReportProgress(string currentFile, long downloadedBytes)
        {
            TxtFileName.Text = $"다운로드 중: {currentFile}";

            double percent = (double)downloadedBytes / _totalBytes * 100;
            ProgressBarDownload.Value = percent;

            long remainBytes = _totalBytes - downloadedBytes;
            TxtSizeInfo.Text = $"{FormatSize(downloadedBytes)} / {FormatSize(_totalBytes)} (남은: {FormatSize(remainBytes)})";

            if (_stopwatch.Elapsed.TotalSeconds > 1 && downloadedBytes > 0)
            {
                double speed = downloadedBytes / _stopwatch.Elapsed.TotalSeconds;
                double remainSec = remainBytes / speed;
                TxtRemainTime.Text = $"예상 남은 시간: {TimeSpan.FromSeconds(remainSec):hh\\:mm\\:ss}";
            }
        }

        private string FormatSize(long bytes)
        {
            if (bytes > 1024 * 1024 * 1024) return $"{bytes / 1024d / 1024d / 1024d:0.##} GB";
            if (bytes > 1024 * 1024) return $"{bytes / 1024d / 1024d:0.##} MB";
            if (bytes > 1024) return $"{bytes / 1024d:0.##} KB";
            return $"{bytes} B";
        }
    }
}
