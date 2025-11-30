using System.Diagnostics;
using System.Windows;

namespace KyoboChatClient
{
    /// <summary>
    /// UploadProgressWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class UploadProgressWindow : Window
    {
        private Stopwatch _stopwatch = new Stopwatch();
        private long _totalBytes;
        private long _uploadedBytes;

        public UploadProgressWindow(string fileName, long fileSize)
        {
            InitializeComponent();
            TxtFileName.Text = $"업로드 중: {System.IO.Path.GetFileName(fileName)}";
            _totalBytes = fileSize;
            _stopwatch.Start();
        }

        public void ReportProgress(long uploadedBytes)
        {
            _uploadedBytes = uploadedBytes;
            double percent = (double)_uploadedBytes / _totalBytes * 100;

            ProgressBarUpload.Value = percent;

            long remainBytes = _totalBytes - _uploadedBytes;
            TxtSizeInfo.Text = $"{FormatSize(_uploadedBytes)} / {FormatSize(_totalBytes)} (남은 용량: {FormatSize(remainBytes)})";

            // 남은 시간 계산
            double elapsedSec = _stopwatch.Elapsed.TotalSeconds;
            if (elapsedSec > 1 && _uploadedBytes > 0)
            {
                double speed = _uploadedBytes / elapsedSec; // bytes per second
                double remainSec = remainBytes / speed;

                TxtRemainTime.Text = $"예상 남은 시간: {TimeSpan.FromSeconds(remainSec):hh\\:mm\\:ss}";
            }
        }

        private string FormatSize(long bytes)
        {
            if (bytes > 1024 * 1024 * 1024)
                return $"{bytes / 1024d / 1024d / 1024d:0.##} GB";
            if (bytes > 1024 * 1024)
                return $"{bytes / 1024d / 1024d:0.##} MB";
            if (bytes > 1024)
                return $"{bytes / 1024d:0.##} KB";
            return $"{bytes} B";
        }
    }

}
