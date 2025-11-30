using KyoboChatClient.Class;
using KyoboChatClient.Models;
using MahApps.Metro.Controls;
using Newtonsoft.Json;
using System.Windows;
using System.Windows.Input;

namespace KyoboChatClient.Views
{
    /// <summary>
    /// UserInfoWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class UserInfoWindow : MetroWindow
    {
        //private readonly HttpClient _http;
        private readonly string _userid;

        public UserInfoWindow(string user_id)
        {
            InitializeComponent();

            //_http = HttpClientFactory.Create();
            _userid = user_id;
            Loaded += async (s, e) => await InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            try
            {
                await LoadUserDetailAsync();  // 여기서 호출

            }
            catch (Exception ex)
            {
                //System.Windows.Application.Current.Shutdown();
                return;
            }
        }

        private void CustomTitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close(); // 닫기 버튼
        }

        private async void UserInfoWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await LoadUserDetailAsync();  // 여기서 호출
        }

        private async Task LoadUserDetailAsync()
        {
            try
            {
                //var res = await _http.GetAsync($"api/user/getUserDetail/{_userid}");
                var res = await HttpClientHelper.GetAsync($"api/user/getUserDetail/{_userid}");
                if (!res.IsSuccessStatusCode) return;

                var json = await res.Content.ReadAsStringAsync();
                var userdetail = JsonConvert.DeserializeObject<UserDetail>(json);

                if (userdetail != null)
                {
                    TxtUserId.Text = userdetail.User_Id;
                    TxtUserName.Text = userdetail.User_Name;
                    TxtDeptName.Text = userdetail.Dept_Nm;
                    TxtPosition.Text = userdetail.Position_Nm;
                    TxtTitle.Text = userdetail.Title_Nm;
                    TxtTelNo.Text = userdetail.Phone;
                    TxtHp.Text = userdetail.H_Phone;
                    TxtEmail.Text = userdetail.Email;
                }
            }
            catch (Exception ex)
            {
                //await this.ShowAppMessageAsync($"상세정보 불러오기 오류: {ex.Message}", "error");
                MessageBox.Show($"상세정보 불러오기 오류: {ex.Message}");
            }
        }
    }
}
