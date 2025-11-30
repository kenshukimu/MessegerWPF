using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KyoboChatClient.Controls
{
    public partial class InlineDialog : UserControl
    {
        public InlineDialog()
        {
            InitializeComponent();
        }

        /// <summary>
        /// 메시지 다이얼로그 표시
        /// </summary>
        public async Task<bool?> Show(string message, string type = "info", bool confirm = false)
        {
            MessageText.Text = message;

            // 배경색과 글자색
            switch (type)
            {
                case "success":
                    RootBorder.Background = (SolidColorBrush)new BrushConverter().ConvertFromString("#2B579A");
                    MessageText.Foreground = Brushes.White;
                    break;
                case "error":
                    RootBorder.Background = (SolidColorBrush)new BrushConverter().ConvertFromString("#FFCCCC");
                    MessageText.Foreground = Brushes.DarkRed;
                    break;
                case "warning":
                    RootBorder.Background = (SolidColorBrush)new BrushConverter().ConvertFromString("#FFE08C");
                    MessageText.Foreground = Brushes.Black;
                    break;
                default:
                    RootBorder.Background = Brushes.White;
                    MessageText.Foreground = Brushes.Black;
                    break;
            }

            // 버튼 초기화
            ButtonPanel.Children.Clear();

            var tcs = new TaskCompletionSource<bool?>();

            // 확인 또는 예/아니오 버튼 추가
            if (confirm)
            {
                ButtonPanel.Children.Add(CreateButton("예", Brushes.DarkRed, () => tcs.TrySetResult(true)));
                ButtonPanel.Children.Add(CreateButton("아니오", Brushes.Gray, () => tcs.TrySetResult(false)));
            }
            else
            {
                ButtonPanel.Children.Add(CreateButton("확인", Brushes.DarkRed, () => tcs.TrySetResult(null)));
            }

            this.Visibility = Visibility.Visible;
            this.Opacity = 1;

            // info, success → 자동 닫힘
            if (type == "info" || type == "success")
            {
                await Task.Delay(1500);
                this.Visibility = Visibility.Collapsed;
                return null;
            }

            // 사용자 선택 대기
            var result = await tcs.Task;
            this.Visibility = Visibility.Collapsed;
            return result;
        }

        private Button CreateButton(string text, Brush color, System.Action onClick)
        {
            var btn = new Button
            {
                Content = text,
                Width = 80,
                Height = 32,
                Margin = new Thickness(6, 0, 6, 0),
                Background = Brushes.Transparent,
                Foreground = color,
                BorderBrush = color,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand,
                FontWeight = FontWeights.SemiBold
            };

            btn.Click += (s, e) => onClick();

            return btn;
        }
    }
}
