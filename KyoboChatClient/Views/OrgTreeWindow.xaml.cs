using KyoboChatClient.Models;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Input;

namespace KyoboChatClient.Views
{
    public partial class OrgTreeWindow : MetroWindow
    {
        public List<User> SelectedUsers { get; private set; } = new();

        public OrgTreeWindow()
        {
            InitializeComponent();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            SelectedUsers = OrgTreeControl.GetCheckedUsers(); // ✅ 체크된 사용자 가져오기
            this.DialogResult = true;
            this.Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }
    }
}
