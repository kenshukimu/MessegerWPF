using KyoboChatClient.Class;
using KyoboChatClient.Helper;
using KyoboChatClient.Views;
using MahApps.Metro.Controls;
using Newtonsoft.Json;
using System.Windows;
using System.Windows.Input;

namespace KyoboChatClient
{
    public partial class LoginWindow : MetroWindow
    {
        //private HttpClient _http;

        public LoginWindow()
        {
            InitializeComponent();

            // ✅ RememberMe 불러오기
            if (Settings.Default.RememberMe)
            {
                chkRemember.IsChecked = true;
                txtUserId.Text = Settings.Default.SavedUserId;
                txtPassword.Password = CryptoHelper.Decrypt(Settings.Default.SavedPassword);
                txtIpAddress.Text = Settings.Default.SavedConnectIp;
            }

            // ✅ HttpClientFactory 사용 (JWT 자동 처리)
            //_http = HttpClientFactory.Create();

            this.PreviewKeyDown += LoginWindow_PreviewKeyDown;  // ✅ Enter 키 처리
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string userId = txtUserId.Text;
            string password = txtPassword.Password;
            string connectIp = txtIpAddress.Text;

            // ✅ 입력값 체크
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(password))
            {
                await AppDialog.Show("아이디 또는 비밀번호를 확인하세요.", "warning");
                return;
            }

            if (string.IsNullOrWhiteSpace(connectIp) || string.IsNullOrWhiteSpace(connectIp))
            {
                await AppDialog.Show("서버주소를 입력하여 주세요.", "warning");
                return;
            }

            // ✅ 로그인 시 입력받은 서버 IP 저장
            Settings.Default.BaseUrl = $"http://{connectIp}:5000/";
            Settings.Default.SavedConnectIp = connectIp;
            Settings.Default.Save();

            // ✅ 여기서 HttpClient 새로 생성
            //_http = HttpClientFactory.Create();

            var req = new { UserId = userId, Password = password };
            //var json = JsonConvert.SerializeObject(req);
            //var content = new StringContent(json, Encoding.UTF8, "application/json");

            try
            {
                //var res = await _http.PostAsync("api/auth/login", content);
                var res = await HttpClientHelper.PostAsync("api/auth/login", req);
                if (res.IsSuccessStatusCode)
                {
                    var body = await res.Content.ReadAsStringAsync();
                    dynamic obj = JsonConvert.DeserializeObject(body)!;

                    string token = obj.token;
                    string userName = obj.userName;
                    string refreshToken = obj.refreshToken;

                    // ✅ JWT 토큰 저장
                    JwtTokenManager.SetToken(token);

                    // ✅ 전역 사용자 정보
                    Global.CurrentUserId = userId;
                    Global.CurrentUserName = userName;
                    Global.JwtToken = token;
                    Global.ConnectIp = connectIp;
                    Global.RefreshToken = refreshToken;

                    // ✅ RememberMe 저장
                    if (chkRemember.IsChecked == true)
                    {
                        Settings.Default.RememberMe = true;
                        Settings.Default.SavedUserId = userId;
                        Settings.Default.SavedPassword = CryptoHelper.Encrypt(password);
                        Settings.Default.SavedUserId = userId;
                        Settings.Default.SavedConnectIp = connectIp;
                    }
                    else
                    {
                        Settings.Default.RememberMe = false;
                        Settings.Default.SavedUserId = string.Empty;
                        Settings.Default.SavedPassword = string.Empty;
                        Settings.Default.SavedConnectIp = string.Empty;
                    }
                    Settings.Default.Save();

                    // ✅ 로그인 성공 알림                   
                    Global.JwtToken = token;
                    //_http.DefaultRequestHeaders.Authorization =
                    //    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Global.JwtToken);

                    // ✅ 비밀번호 초기값(예: "1")인 경우
                    if (password == "1")
                    {
                        var changePwdWin = new ChangePasswordWindow(Global.CurrentUserId)
                        {
                            Owner = this
                        };

                        var result = changePwdWin.ShowDialog();

                        if (result == true)
                        {
                            // ✅ 비밀번호 변경 완료 → 다시 로그인 필요
                            await AppDialog.Show("비밀번호가 변경되었습니다. 다시 로그인해주세요.", "success");

                            // 로그인창 초기화
                            txtPassword.Password = "";
                            return; // ❌ 메인윈도우로 안 넘어감
                        }
                        else
                        {
                            await AppDialog.Show("비밀번호 변경 후 이용 가능합니다.", "warning");
                            return;
                        }
                    }

                    // ✅ SignalR 연결
                    var main = new MainWindow(Global.CurrentUserId);
                    RemoteSignalRService.Instance.OnStatusLog += main.UpdateServerStatus;


                    await SignalRService.Instance.ConnectAsync(Global.CurrentUserId, Global.JwtToken);

                    await RemoteSignalRService.Instance.ConnectAsync(Settings.Default.BaseUrl, Global.JwtToken, Global.CurrentUserId);

                    // DB에 접속정보 등록
                    var dto = new
                    {
                        UserId = Global.CurrentUserId,
                        ConnectionId = SignalRService.Instance.Connection.ConnectionId
                    };

                    //json = JsonConvert.SerializeObject(dto);
                    //content = new StringContent(json, Encoding.UTF8, "application/json");

                    //res = await _http.PostAsync("api/user/connection", content);
                    res = await HttpClientHelper.PostAsync("api/user/connection", dto);

                    if (!res.IsSuccessStatusCode)
                    {
                        await AppDialog.Show("서버 오류로 접속 정보를 등록할 수 없습니다.", "error");
                        return;
                    }

                    body = await res.Content.ReadAsStringAsync();
                    bool isAllowed = JsonConvert.DeserializeObject<bool>(body);

                    if (!isAllowed)
                    {
                        await AppDialog.Show("라이선스 제한으로 접속할 수 없습니다.", "error");
                        Application.Current.Shutdown();
                        return;
                    }

                    await AppDialog.Show($"{Global.CurrentUserName}님 환영합니다!");

                    // ✅ 메인 윈도우 실행
                    //var main = new MainWindow(Global.CurrentUserId);
                    Application.Current.MainWindow = main;
                    main.Show();
                    this.Close();
                }
                else
                {
                    await AppDialog.Show("아이디 또는 비밀번호를 확인하세요.", "warning");
                }
            }
            catch (Exception ex)
            {
                await AppDialog.Show($"서버 연결 실패: {ex.Message}", "error");
            }
        }

        // ✅ 창 드래그 이동
        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                this.DragMove();
        }

        // ✅ 닫기 버튼
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        // ✅ Enter 키 → 로그인 실행
        private void LoginWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                BtnLogin_Click(sender, e);
            }
        }

        private void BtnRegister_Click(object sender, RoutedEventArgs e)
        {
            // 사용자 등록 창 띄우기
            var registerWindow = new RegisterWindow
            {
                Owner = this // 부모창을 LoginWindow로 설정
            };
            registerWindow.ShowDialog(); // 모달로 띄움
        }
    }
}
