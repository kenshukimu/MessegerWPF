using System;
using System.Windows;
using System.Windows.Controls;

namespace KyoboChatClient.Views
{
    public partial class EmojiWindow : Window
    {
        public event Action<string>? EmojiSelected;
        private bool _isClosing = false; // ✅ 닫는 중 플래그

        public EmojiWindow()
        {
            InitializeComponent();
            Deactivated += EmojiWindow_Deactivated;
        }

        private void EmojiWindow_Deactivated(object? sender, EventArgs e)
        {
            // ✅ 닫는 중이라면 무시
            if (_isClosing) return;
            _isClosing = true;
            try
            {
                Close();
            }
            catch { /* 무시 */ }
        }

        private void Emoji_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Content is Emoji.Wpf.TextBlock emojiBlock)
            {
                EmojiSelected?.Invoke(emojiBlock.Text);
            }

            // ✅ 안전하게 닫기
            if (!_isClosing)
            {
                _isClosing = true;
                Close();
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            _isClosing = true;
        }
    }
}
