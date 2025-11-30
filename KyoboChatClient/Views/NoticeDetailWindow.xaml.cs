using KyoboChatClient.Models;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Input;

namespace KyoboChatClient
{
    public partial class NoticeDetailWindow : MetroWindow
    {
        private readonly Notice _notice;

        public NoticeDetailWindow(Notice notice)
        {
            InitializeComponent();
            _notice = notice;
            DataContext = notice;

            Loaded += NoticeDetailWindow_Loaded;
        }

        private async void NoticeDetailWindow_Loaded(object sender, EventArgs e)
        {
            // WebView2 초기화
            //await ContentView.EnsureCoreWebView2Async();

            if (App.SharedWebViewEnv == null)
            {
                MessageBox.Show("WebView2 환경이 초기화되지 않았습니다.", "Error");
                return;
            }

            // 전역 WebView2 환경을 그대로 사용
            await ContentView.EnsureCoreWebView2Async(App.SharedWebViewEnv);

            Console.WriteLine("✅ WebView2 Editor 초기화 완료");


            // HTML 본문 로드
            string html = $@"
                <html>
                  <head>
                    <meta charset='UTF-8'>
                    <style>
                        body {{ font-family: 'Segoe UI', sans-serif; font-size:14px; margin:10px; }}
                    </style>
                  </head>
                  <body>
                    {_notice.Content}
                  </body>
                </html>";
            ContentView.NavigateToString(html);
        }

        private void CustomTitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                this.DragMove(); // 창 드래그 가능
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close(); // 닫기 버튼 클릭 시 창 닫기
        }
    }
}
