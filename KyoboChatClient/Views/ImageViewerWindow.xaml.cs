using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace KyoboChatClient.Views
{
    public partial class ImageViewerWindow : Window
    {
        private double _currentZoom = 1.0;
        private double _rotation = 0.0;

        public ImageViewerWindow(string imagePath)
        {
            InitializeComponent();

            try
            {
                if (!File.Exists(imagePath))
                    throw new FileNotFoundException("이미지 파일이 존재하지 않습니다.", imagePath);

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(imagePath, UriKind.Absolute);
                bmp.EndInit();

                MainImage.Source = bmp;
                this.Cursor = Cursors.Hand;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"이미지를 불러올 수 없습니다.\n{ex.Message}",
                    "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                this.Close();
            }
        }

        // ✅ ESC로 닫기
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
                this.Close();
        }

        // ✅ 클릭으로 닫기
        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed ||
                e.RightButton == MouseButtonState.Pressed)
                this.Close();
        }

        // ✅ 마우스 휠 확대/축소
        private void ScrollViewer_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (e.Delta > 0)
                Zoom(1.1);
            else
                Zoom(0.9);
        }

        // ✅ 버튼: 확대
        private void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            Zoom(1.1);
        }

        // ✅ 버튼: 축소
        private void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            Zoom(0.9);
        }

        // ✅ 버튼: 회전
        private void Rotate_Click(object sender, RoutedEventArgs e)
        {
            _rotation += 90;
            if (_rotation >= 360) _rotation = 0;
            ImageRotate.Angle = _rotation;
        }

        // ✅ 공통 확대/축소 로직
        private void Zoom(double factor)
        {
            _currentZoom *= factor;
            _currentZoom = Math.Clamp(_currentZoom, 0.2, 5.0);
            ImageScale.ScaleX = _currentZoom;
            ImageScale.ScaleY = _currentZoom;
        }
    }
}
