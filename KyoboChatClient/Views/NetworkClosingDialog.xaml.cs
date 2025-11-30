using System.Windows;

namespace KyoboChatClient.Views
{
    public partial class NetworkClosingDialog : Window
    {
        public NetworkClosingDialog()
        {
            InitializeComponent();
        }

        public async Task ShowForSecondsAsync(int seconds)
        {
            Show(); // 창 표시
            for (int i = seconds; i > 0; i--)
            {
                TxtTimer.Text = $"잠시만 기다려주세요 ({i}초)";
                await Task.Delay(1000);
            }
            Close();
        }
    }
}
