using KyoboChatClient.Class;
using KyoboChatClient.Helpers;
using KyoboChatClient.Model;
using KyoboChatClient.Models;
using MahApps.Metro.Controls;
using Microsoft.AspNetCore.SignalR.Client;
using Newtonsoft.Json;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace KyoboChatClient.Views
{
    /// <summary>
    /// UserInfoEditWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    /// 
    public partial class UserInfoEditWindow : MetroWindow
    {

        public ObservableCollection<Department> Departments { get; set; } = new();
        public ObservableCollection<string> PositionList { get; set; } = new();
        public ObservableCollection<string> TitleList { get; set; } = new();
        private readonly string _userid;

        public UserInfoEditWindow(string user_id)
        {
            InitializeComponent();
            _userid = user_id;
            DataContext = this; // ✅ ComboBox 바인딩용

            Loaded += async (s, e) => await InitializeAsync();
        }

        private async Task InitializeAsync()
        {
            await LoadDepartmentsAsync();
            await LoadCodesAsync("POSITION", cmbPosition);
            await LoadCodesAsync("TITLE", cmbTitle);

            var res = await HttpClientHelper.GetAsync($"api/user/getUserDetail/{_userid}");
            if (!res.IsSuccessStatusCode) return;

            var json = await res.Content.ReadAsStringAsync();
            var userdetail = JsonConvert.DeserializeObject<UserDetail>(json);

            if (userdetail != null)
            {
                // 값 채우기
                txtUserId.Text = userdetail.User_Id;
                txtUserName.Text = userdetail.User_Name;
                txtPhone.Text = userdetail.Phone;
                txtEmail.Text = userdetail.Email;

                txtHPhone.Text = userdetail.H_Phone;
                // 부서 ComboBox 설정
                if (!string.IsNullOrEmpty(userdetail.Dept_Id))
                    cmbDepartment.SelectedValue = userdetail.Dept_Id;

                if (!string.IsNullOrEmpty(userdetail.Position_Cd))
                    cmbPosition.SelectedValue = userdetail.Position_Cd;

                if (!string.IsNullOrEmpty(userdetail.Title_Cd))
                    cmbTitle.SelectedValue = userdetail.Title_Cd;

                // 비밀번호는 DB에 해시로 저장되니 일반적으로 표시하지 않음
                //txtPassword.Clear();

                // ✅ 수정 모드 전환
                txtUserId.IsReadOnly = true;
            }
        }

        private async Task LoadDepartmentsAsync()
        {
            try
            {
                var res = await HttpClientHelper.GetAsync("api/common/getDepartmentList");
                if (!res.IsSuccessStatusCode)
                {
                    //await AppDialog.Show("부서 목록 불러오기 실패", "error");
                    await ShowDialogAsync($"부서 목록 불러오기 실패", "error");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var departments = JsonConvert.DeserializeObject<List<Department>>(json);

                if (departments != null)
                {
                    // 콤보박스 데이터 바인딩
                    cmbDepartment.ItemsSource = departments;
                    cmbDepartment.DisplayMemberPath = "Dept_Name"; // 보여줄 텍스트
                    cmbDepartment.SelectedValuePath = "Dept_Id";   // 실제 값
                }
            }
            catch (Exception ex)
            {
                await ShowDialogAsync($"부서 목록 로드 오류: {ex.Message}", "error");
            }
        }

        private async Task LoadCodesAsync(string groupId, System.Windows.Controls.ComboBox comboBox)
        {
            try
            {
                var res = await HttpClientHelper.GetAsync($"api/common/{groupId}");
                if (!res.IsSuccessStatusCode)
                {
                    //await AppDialog.Show($"{groupId} 코드 불러오기 실패", "error");
                    await ShowDialogAsync($"{groupId} 코드 불러오기 실패", "error");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var codes = JsonConvert.DeserializeObject<List<CodeDto>>(json);

                if (codes != null)
                {
                    comboBox.ItemsSource = codes;
                    comboBox.DisplayMemberPath = "CodeName";
                    comboBox.SelectedValuePath = "CodeId";
                }
            }
            catch (Exception ex)
            {
                await ShowDialogAsync($"{groupId} 코드 로드 오류", "error");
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

        // 숫자만 입력 허용
        private void txtHPhone_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        // 마스킹 (XXX-XXXX-XXXX)
        private void txtHPhone_TextChanged(object sender, TextChangedEventArgs e)
        {
            var tb = sender as System.Windows.Controls.TextBox;
            if (tb == null) return;

            int caret = tb.CaretIndex;
            int oldLength = tb.Text.Length;

            string digits = new string(tb.Text.Where(char.IsDigit).ToArray());
            if (digits.Length > 11)
                digits = digits.Substring(0, 11);

            string formatted;
            if (digits.Length <= 3)
                formatted = digits;
            else if (digits.Length <= 7)
                formatted = $"{digits.Substring(0, 3)}-{digits.Substring(3)}";
            else
                formatted = $"{digits.Substring(0, 3)}-{digits.Substring(3, 4)}-{digits.Substring(7)}";

            // 텍스트가 실제로 변경될 때만 수행 (무한루프 방지)
            if (tb.Text != formatted)
            {
                int diff = formatted.Length - oldLength;

                tb.Text = formatted;

                // 커서 위치를 기존 입력 방향 기준으로 복원
                tb.CaretIndex = Math.Max(0, Math.Min(caret + diff, tb.Text.Length));
            }
        }


        // 사용자ID: 영어와 숫자만 허용
        private void txtUserId_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            // 입력값이 영문 또는 숫자인지 확인
            e.Handled = !e.Text.All(ch => char.IsLetterOrDigit(ch));
        }

        // ✅ 저장 버튼 클릭
        private async void BtnSaveUser_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var user = new UserInfo
                {
                    User_Id = txtUserId.Text,
                    User_Name = txtUserName.Text,
                    Phone = txtPhone.Text,
                    H_Phone = txtHPhone.Text,
                    Email = txtEmail.Text,
                    Dept_Id = cmbDepartment.SelectedValue?.ToString(),
                    Is_Active = "Y",
                    Position_Cd = cmbPosition.SelectedValue?.ToString(),
                    Title_Cd = cmbTitle.SelectedValue?.ToString(),
                    IpAddress = ""
                };

                var res = await HttpClientHelper.PutAsync($"api/user/updateUser", user);

                if (res.IsSuccessStatusCode)
                    //await ShowDialogAsync($"사용자 {txtUserId.Text} 수정 완료", "success");
                    NotificationHelper.ShowToast($"사용자 {txtUserId.Text} 수정 완료", "success");

                else
                    await ShowDialogAsync($"수정 실패: {res.StatusCode}", "error");

                var connection = SignalRService.Instance.Connection;
                if (connection != null && connection.State == HubConnectionState.Connected)
                {
                    await connection.InvokeAsync("UserChangedAsync", txtUserId.Text, txtUserName.Text);
                }

            }
            catch (Exception ex)
            {
                MessageBox.Show($"오류: {ex.Message}");
            }
        }

        private async Task<bool?> ShowDialogAsync(string message, string type = "info", bool confirm = false)
        {
            DialogOverlay.Visibility = Visibility.Visible;
            DialogOverlay.IsHitTestVisible = true;

            var result = await InlineDialog.Show(message, type, confirm);

            DialogOverlay.Visibility = Visibility.Collapsed;
            DialogOverlay.IsHitTestVisible = false;

            return result;
        }
    }
}
