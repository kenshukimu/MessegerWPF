using KyoboChatClient.Class;
using MahApps.Metro.Controls;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace KyoboChatClient.Views
{
    /// <summary>
    /// ChangePasswordWindow.xaml에 대한 상호 작용 논리
    /// </summary>
    public partial class ChangePasswordWindow : MetroWindow
    {
        private readonly string _userId;   // 부모창에서 받은 사용자 ID
        //private readonly HttpClient _http;

        public ChangePasswordWindow(string userId)
        {
            InitializeComponent();
            _userId = userId;
            //_http = Class.HttpClientFactory.Create();
        }

        // 🔹 새 비밀번호 입력 시 규칙 체크
        private void TxtNewPassword_PasswordChanged(object sender, RoutedEventArgs e)
        {
            var pwd = TxtNewPassword.Password;

            UpdateRule(RuleLength, pwd.Length >= 8 && pwd.Length <= 20);
            UpdateRule(RuleUpper, Regex.IsMatch(pwd, "[A-Z]"));
            UpdateRule(RuleLower, Regex.IsMatch(pwd, "[a-z]"));
            UpdateRule(RuleNumber, Regex.IsMatch(pwd, "[0-9]"));
            UpdateRule(RuleSpecial, Regex.IsMatch(pwd, "[!@#$%^&*]"));

            TxtStatus.Text = "";
        }

        // 🔹 규칙 표시 업데이트 (✔/✖)
        private void UpdateRule(System.Windows.Controls.TextBlock rule, bool isValid)
        {
            if (isValid)
            {
                if (!rule.Text.Contains("✔"))
                    rule.Text = rule.Text.Replace("✖", "✔");
                rule.Foreground = Brushes.Green;
            }
            else
            {
                if (!rule.Text.Contains("✖"))
                    rule.Text = rule.Text.Replace("✔", "✖");
                rule.Foreground = Brushes.Gray;
            }
        }

        // 🔹 확인 버튼
        private async void BtnConfirm_Click(object sender, RoutedEventArgs e)
        {
            var currentPwd = TxtCurrentPassword.Password;
            var newPwd = TxtNewPassword.Password;
            var confirmPwd = TxtConfirmPassword.Password;

            try
            {
                if (string.IsNullOrEmpty(currentPwd?.Trim()) ||
                    string.IsNullOrEmpty(newPwd?.Trim()) ||
                    string.IsNullOrEmpty(confirmPwd?.Trim()))
                {
                    //await this.ShowAppMessageAsync("경고", "모든 항목을 입력해야 합니다.", "warning");
                    await AppDialog.Show("모든 항목을 입력해야 합니다.", "warning");
                    return;
                }
                if (newPwd != confirmPwd)
                {
                    //await this.ShowAppMessageAsync("경고", "새 비밀번호가 일치하지 않습니다..", "warning");
                    await AppDialog.Show("새 비밀번호가 일치하지 않습니다..", "warning");
                    return;
                }

                if (!(newPwd.Length >= 8 && newPwd.Length <= 20
                    && Regex.IsMatch(newPwd, "[A-Z]")
                    && Regex.IsMatch(newPwd, "[a-z]")
                    && Regex.IsMatch(newPwd, "[0-9]")
                    && Regex.IsMatch(newPwd, "[!@#$%^&*]")))
                {

                    //await this.ShowAppMessageAsync("경고", "비밀번호 규칙을 모두 충족해야 합니다.", "warning");
                    await AppDialog.Show("비밀번호 규칙을 모두 충족해야 합니다.", "warning");
                    return;
                }

                var dto = new
                {
                    UserId = _userId,
                    CurrentPassword = currentPwd,
                    NewPassword = newPwd
                };

                //var json = JsonConvert.SerializeObject(dto);
                //var content = new StringContent(json, Encoding.UTF8, "application/json");
                //var res = await _http.PostAsync("api/user/change-password", content);
                var res = await HttpClientHelper.PostAsync("api/user/change-password", dto);
                if (res.IsSuccessStatusCode)
                {
                    //await this.ShowAppMessageAsync("정보", "비밀번호가 성공적으로 변경되었습니다. 다시 로그인하세요.", "info");
                    await AppDialog.Show("비밀번호가 성공적으로 변경되었습니다. 다시 로그인하세요.", "info");

                    // ✅ 성공 시 DialogResult = true 로 설정
                    this.DialogResult = true;

                    // 1~2초 대기 후 창 닫기 (사용자 메시지 볼 시간)
                    await Task.Delay(1500);
                    this.Close();
                }
                else
                {
                    var error = await res.Content.ReadAsStringAsync();
                    TxtStatus.Foreground = Brushes.Red;
                    TxtStatus.Text = $"변경 실패: {error}";

                    //await this.ShowAppMessageAsync("에러", $"변경 실패: {error}", "error");
                    await AppDialog.Show($"변경 실패: {error}", "error");

                }
            }
            catch (Exception ex)
            {
                //await this.ShowAppMessageAsync("에러", $"서버 오류: {ex.Message}", "error");
                await AppDialog.Show($"서버 오류: {ex.Message}", "error");
            }
        }

        // 🔹 취소 버튼
        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
