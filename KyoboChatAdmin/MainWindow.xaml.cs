using KyoboChatAdmin.Helpers;
using KyoboChatAdmin.Model;
using KyoboChatAdmin.Models;
using MahApps.Metro.Controls;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;

namespace KyoboChatAdmin
{
    public partial class MainWindow : MetroWindow
    {
        private readonly HttpClient _http;
        private HubConnection _connection;
        private string? _connectId;
        private ObservableCollection<User> _users = new ObservableCollection<User>();
        // 등록된 사용자 리스트 (ObservableCollection → DataGrid 자동 반영)
        private ObservableCollection<UserInfo> _registeredUsers = new ObservableCollection<UserInfo>();

        private bool _isEditMode = false;

        private Process _serverProcess;

        private NotifyIcon _notifyIcon;
        private bool _isExit;
        private int maxUsers = 0;

        public class LicenseResponse
        {
            public bool IsValid { get; set; }
            public string Reason { get; set; }
            public LicensePayload Payload { get; set; }
        }

        public class LicensePayload
        {
            public string App { get; set; }
            public string Start { get; set; }
            public string End { get; set; }
            public int MaxUsers { get; set; }
            public string Edition { get; set; }
            public string Nonce { get; set; }
        }

        public MainWindow()
        {
            InitializeComponent();
            InitTray();   // ✅ 트레이 초기화

            _http = new HttpClient { BaseAddress = new Uri(Settings.Default.BaseUrl) };
            _http.DefaultRequestHeaders.Add("X-API-KEY", "MY-SECRET-ADMIN-KEY-1234");

            _connection = new HubConnectionBuilder()
                .WithUrl($"{Settings.Default.BaseUrl}chathub")
                .WithAutomaticReconnect()
                .Build();

            Loaded += async (s, e) => await InitializeAsync();

            // 콘솔 출력 이벤트 연결
            App.ServerOutputReceived += data =>
            {
                Dispatcher.Invoke(() =>
                {
                    txtServerConsole.AppendText(data + Environment.NewLine);
                    txtServerConsole.ScrollToEnd();
                });
            };
            //Closed += (s, e) => StopSignalRServer();
        }

        #region 서버 실행/종료
        //private async void StartSignalRServer()
        //{
        //    try
        //    {
        //        string exePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SignalRServer.exe");

        //        if (!File.Exists(exePath) || Process.GetProcessesByName("SignalRServer").Any())
        //            return;

        //        _serverProcess = new Process
        //        {
        //            StartInfo = new ProcessStartInfo
        //            {
        //                FileName = exePath,
        //                WorkingDirectory = Path.GetDirectoryName(exePath),
        //                UseShellExecute = true,
        //                CreateNoWindow = true
        //            }
        //        };
        //        _serverProcess.Start();
        //    }
        //    catch (Exception ex)
        //    {
        //        await AppDialog.Show($"SignalR 서버 실행 오류: {ex.Message}", "errro");
        //    }
        //}

        //private void StopSignalRServer()
        //{
        //    try
        //    {
        //        if (_serverProcess != null && !_serverProcess.HasExited)
        //        {
        //            _serverProcess.Kill();
        //            _serverProcess.Dispose();
        //            _serverProcess = null;
        //        }
        //    }
        //    catch { /* 무시 */ }
        //}
        #endregion

        #region 초기화
        private async Task InitializeAsync()
        {
            ShowLoading(true);

            try
            {
                var res = await _http.GetAsync("api/Health/GetLicense");
                if (!res.IsSuccessStatusCode)
                {
                    await AppDialog.Show("라이선스 정보를 불러오지 못했습니다.", "error");
                    return;
                }

                // JSON 문자열 읽기
                string json = await res.Content.ReadAsStringAsync();

                // JSON → 객체 변환
                var license = JsonConvert.DeserializeObject<LicenseResponse>(json);

                if (license != null && license.IsValid)
                {
                    Console.WriteLine($"✅ 라이선스 정상. MaxUsers={license.Payload.MaxUsers}, Edition={license.Payload.Edition}");
                    //인원수 체크
                    maxUsers = license.Payload.MaxUsers;
                }
                else
                {
                    ShowLoading(false);
                    await AppDialog.Show($"라이선스 오류: {license?.Reason}", "error");
                    System.Windows.Application.Current.Shutdown();
                }

                //await Task.Run(async () =>
                //{
                //    await wvNoticeEditor.Dispatcher.InvokeAsync(async () =>
                //    {
                //        await wvNoticeEditor.EnsureCoreWebView2Async();
                //    });
                //});

                //string htmlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "editor.html");
                //wvNoticeEditor.Source = new Uri(htmlPath);

                //await InitWebView2Async();

                //await Dispatcher.InvokeAsync(async () =>
                //{
                //    await wvNoticeEditor.EnsureCoreWebView2Async();
                //    string htmlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "editor.html");
                //    wvNoticeEditor.Source = new Uri(htmlPath);
                //});

                //if (App.SharedWebViewEnv == null)
                //{
                //    System.Windows.MessageBox.Show("WebView2 환경이 초기화되지 않았습니다.", "Error");
                //    return;
                //}

                // 전역 WebView2 환경을 그대로 사용
                wvNoticeEditor.EnsureCoreWebView2Async(App.SharedWebViewEnv);

                string htmlPath = Path.Combine(AppContext.BaseDirectory, "editor.html");
                wvNoticeEditor.Source = new Uri(htmlPath);

                Console.WriteLine("✅ WebView2 Editor 초기화 완료");


                await _connection.StartAsync();
                //_connectId = _connection.ConnectionId;

                if (_connection.State == HubConnectionState.Connected)
                {
                    _connectId = _connection.ConnectionId;
                    Console.WriteLine($"[DEBUG] SignalR 연결 성공, ID = {_connectId}");
                }
                else
                {
                    await AppDialog.Show($"SignalR 연결 실패. 프로그램을 종료합니다.", "errro");
                    System.Windows.Application.Current.Shutdown();
                    return;
                }

                SetupSignalREvents();

                await LoadActiveUsersAsync();
                await LoadUsersAsync();
                await LoadNoticesAsync();
                await LoadDepartmentsAsync();

                await LoadCodesAsync("POSITION", cmbPosition);
                await LoadCodesAsync("TITLE", cmbTitle);

            }
            catch (Exception ex)
            {
                ShowLoading(false);
                await AppDialog.Show($"SignalR 연결 실패. 프로그램을 종료합니다.", "errro");
                System.Windows.Application.Current.Shutdown();
                return;
            }
            finally
            {
                ShowLoading(false);
            }
        }

        private async Task InitWebView2Async()
        {
            //try
            //{
            //    if (wvNoticeEditor.CoreWebView2 != null)
            //        return;

            //    await Dispatcher.InvokeAsync(async () =>
            //    {
            //        var env = await CoreWebView2Environment.CreateAsync();
            //        await wvNoticeEditor.EnsureCoreWebView2Async(env);
            //        string htmlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "editor.html");
            //        wvNoticeEditor.Source = new Uri(htmlPath);
            //        Console.WriteLine("✅ WebView2 초기화 완료 및 editor.html 로드");
            //    });
            //}
            //catch (Exception ex)
            //{
            //    System.Windows.MessageBox.Show($"WebView2 초기화 중 오류 발생: {ex.Message}", "Error");
            //}

            try
            {
                // 🔹 App 실행 폴더 내 캐시 폴더 (관리자 권한에서도 접근 가능)
                string cachePath = Path.Combine(AppContext.BaseDirectory, "WVCache");
                Directory.CreateDirectory(cachePath);

                // 🔹 GPU 비활성화 옵션 (VM, 보안PC 호환성 개선)
                var options = new CoreWebView2EnvironmentOptions("--disable-gpu --disable-software-rasterizer");

                // 🔹 WebView2 런타임 환경 생성
                var env = await CoreWebView2Environment.CreateAsync(null, cachePath, options);

                // 🔹 CoreWebView2 초기화 완료 이벤트
                wvNoticeEditor.CoreWebView2InitializationCompleted += (s, args) =>
                {
                    if (args.IsSuccess)
                    {
                        Console.WriteLine("✅ WebView2 초기화 성공");
                        Console.WriteLine($"브라우저 버전: {wvNoticeEditor.CoreWebView2.Environment.BrowserVersionString}");
                    }
                    else
                    {
                        System.Windows.MessageBox.Show($"WebView2 초기화 실패: {args.InitializationException.Message}", "Error");
                    }
                };

                // 🔹 이미 초기화되어 있지 않다면 초기화 진행
                if (wvNoticeEditor.CoreWebView2 == null)
                    await wvNoticeEditor.EnsureCoreWebView2Async(env);

                // 🔹 테스트용 HTML 로드
                string html = @"
                <html>
                <body style='font-family:sans-serif; text-align:center; margin-top:50px;'>
                    <h1 style='color:#0078D7;'>✅ WebView2 동작 테스트 성공</h1>
                    <p>이 화면이 보이면 런타임이 정상 설치된 것입니다.</p>
                    <p><a href='https://www.microsoft.com/edge'>Edge 열기</a></p>
                </body>
                </html>";

                string tempFile = Path.Combine(AppContext.BaseDirectory, "test.html");
                File.WriteAllText(tempFile, html);
                wvNoticeEditor.Source = new Uri(tempFile);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"WebView2 초기화 실패: {ex.Message}", "Error");
            }
        }

        /// <summary>
        /// ✅ 종료 시 WebView2 리소스 정리
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            try
            {
                wvNoticeEditor?.Dispose();
            }
            catch { }

            base.OnClosed(e);
        }

        private void SetupSignalREvents()
        {
            _connection.On<string, bool, string>("UserStatusChanged", (userId, isOnline, ipAddress) =>
            {
                Dispatcher.Invoke(() =>
                {
                    var user = _users.FirstOrDefault(u => u.UserId == userId);

                    if (isOnline && user == null)
                    {
                        _users.Add(new User
                        {
                            UserId = userId,
                            ConnectionId = Guid.NewGuid().ToString(),
                            IpAddress = ipAddress
                        });
                    }
                    else if (!isOnline && user != null)
                    {
                        _users.Remove(user);
                    }
                });
            });
        }
        #endregion

        #region 모델
        public class User
        {
            public string ConnectionId { get; set; }
            public string UserId { get; set; }
            public string IpAddress { get; set; }
        }

        public class NoticeInfo
        {
            public string Notice_Id { get; set; }
            public string Title { get; set; }
            public string Content { get; set; }
            public string Created_By { get; set; }
            public DateTime Created_At { get; set; }
        }
        #endregion

        #region 접속자 관리
        private async Task LoadActiveUsersAsync()
        {
            try
            {
                var res = await _http.GetAsync("api/admin/activeUsers");
                if (!res.IsSuccessStatusCode)
                {
                    ShowLoading(false);
                    await AppDialog.Show($"접속자 불러오기 실패", "errro");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var users = JsonConvert.DeserializeObject<ObservableCollection<User>>(json) ?? new ObservableCollection<User>();

                //if(users != null &&  users.Count > maxUsers) {
                //    ShowLoading(false);
                //    await AppDialog.Show($"라이선스  설정된 사용자 수를 초과하였습니다.", "error");
                //    System.Windows.Application.Current.Shutdown();
                //}

                foreach (var u in users.Where(u => u.ConnectionId == _connectId))
                    u.UserId = "관리자";

                _users = users;
                dgUsers.ItemsSource = _users;
            }
            catch (Exception ex)
            {
                ShowLoading(false);
                await AppDialog.Show($"접속자 불러오기 실패: {ex.Message}", "errro");
            }
        }

        private async Task LoadDepartmentsAsync()
        {
            try
            {
                var res = await _http.GetAsync("api/common/getDepartmentList");
                if (!res.IsSuccessStatusCode)
                {
                    await AppDialog.Show("부서 목록 불러오기 실패", "error");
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
                await AppDialog.Show($"부서 목록 로드 오류: {ex.Message}", "error");
            }
        }

        private async Task LoadCodesAsync(string groupId, System.Windows.Controls.ComboBox comboBox)
        {
            try
            {
                var res = await _http.GetAsync($"api/common/{groupId}");
                if (!res.IsSuccessStatusCode)
                {
                    await AppDialog.Show($"{groupId} 코드 불러오기 실패", "error");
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
                await AppDialog.Show($"{groupId} 코드 로드 오류: {ex.Message}", "error");
            }
        }

        //사용자 정보 가져오기
        private async Task LoadUsersAsync()
        {
            try
            {

                var res = await _http.GetAsync("api/admin/getUsers");

                if (!res.IsSuccessStatusCode)
                {
                    ShowLoading(false);
                    await AppDialog.Show($"사용자 불러오기 실패", "errro");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var users = JsonConvert.DeserializeObject<ObservableCollection<UserInfo>>(json) ?? new ObservableCollection<UserInfo>();

                _registeredUsers = users;

                TXTuserCnt.Text = "현재 사용자 수 : " + users.Count + "명";

                if (users.Count > maxUsers)
                {
                    ShowLoading(false);
                    await AppDialog.Show($"라이선스 오류: {maxUsers}명 이상 사용하지 못합니다. ", "error");
                    System.Windows.Application.Current.Shutdown();
                }

                if (users.Count == maxUsers)
                {
                    btnSaveUser.IsEnabled = false;
                }

                dgRegisteredUsers.ItemsSource = _registeredUsers;
            }
            catch (Exception ex)
            {
                ShowLoading(false);
                await AppDialog.Show($"접속자 불러오기 실패: {ex.Message}", "errro");
            }
        }

        private async void BtnKick_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not System.Windows.Controls.Button btn || btn.Tag is null) return;

            var res = await _http.PostAsync($"api/admin/forceLogout/{btn.Tag}", null);
            if (res.IsSuccessStatusCode)
            {
                ShowLoading(false);
                await AppDialog.Show($"사용자 강퇴 완료", "success");
                await LoadActiveUsersAsync();
            }
            else
            {
                ShowLoading(false);
                await AppDialog.Show($"강퇴 실패", "error");
            }
        }
        #endregion

        #region 공지사항 관리
        private async Task LoadNoticesAsync()
        {
            try
            {
                var res = await _http.GetAsync("api/admin/notices?limit=50");
                if (!res.IsSuccessStatusCode)
                {
                    ShowLoading(false);
                    await AppDialog.Show($"공지사항 불러오기 실패", "error");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var notices = JsonConvert.DeserializeObject<ObservableCollection<NoticeInfo>>(json) ?? new ObservableCollection<NoticeInfo>();
                dgNotices.ItemsSource = notices;
            }
            catch (Exception ex)
            {
                ShowLoading(false);
                //await AppDialog.Show($"공지사항 로드 오류: {ex.Message}", "error");
                NotificationHelper.ShowToast("📩 [메신저] 오류", $"공지사항 로드 오류: {ex.Message}", "error");
            }
        }

        private async void BtnNotice_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtNoticeTitle.Text))
            {
                ShowLoading(false);
                //await AppDialog.Show($"제목을 입력하세요.", "warning");
                NotificationHelper.ShowToast("📩 [메신저] 안내", "제목을 입력하세요.", "warning");
                return;
            }

            try
            {
                string result = await wvNoticeEditor.ExecuteScriptAsync("getEditorContent();");
                string base64 = result.Trim('"');
                string contentHtml = Uri.UnescapeDataString(Encoding.UTF8.GetString(Convert.FromBase64String(base64)));

                if (string.IsNullOrWhiteSpace(contentHtml))
                {
                    ShowLoading(false);
                    //await AppDialog.Show($"내용을 입력하세요", "warning");
                    NotificationHelper.ShowToast("📩 [메신저] 안내", "내용을 입력하세요.", "warning");
                    return;
                }

                var notice = new { Title = txtNoticeTitle.Text, Content = contentHtml };
                var json = JsonConvert.SerializeObject(notice);
                var res = await _http.PostAsync("api/admin/pushNotice", new StringContent(json, Encoding.UTF8, "application/json"));

                if (res.IsSuccessStatusCode)
                {
                    var noticeId = await res.Content.ReadAsStringAsync();

                    if (_connection?.State == HubConnectionState.Connected)
                        await _connection.InvokeAsync("ReceiveNoticeDataAsync", noticeId);

                    ShowLoading(false);
                    //await AppDialog.Show($"공지 발송 완료", "success");
                    //NotificationHelper.ShowToast("📩 [메신저] 안내", "공지가 정상적으로 발송되었습니다.");
                    txtNoticeTitle.Clear();

                    await wvNoticeEditor.ExecuteScriptAsync("tinymce.get('editor').setContent('')");
                    await LoadNoticesAsync();
                }
                else
                {
                    ShowLoading(false);
                    //await AppDialog.Show($"공지 발송 실패: {res.StatusCode}", "error");
                    NotificationHelper.ShowToast("📩 [메신저] 오류", $"공지 발송 실패: {res.StatusCode}", "error");
                }
            }
            catch (Exception ex)
            {
                ShowLoading(false);
                //await AppDialog.Show($"공지 발송 오류: {ex.Message}", "error");
                NotificationHelper.ShowToast("📩 [메신저] 오류", $"공지 발송 오류: {ex.Message}", "error");
            }
        }

        private async void BtnClearEditor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ShowLoading(false);
                await wvNoticeEditor.ExecuteScriptAsync("tinymce.get('editor').setContent('')");
                //await AppDialog.Show($"에디터 내용이 초기화되었습니다", "success");
                NotificationHelper.ShowToast("📩 [메신저] 안내", "에디터 내용이 초기화되었습니다.");
            }
            catch (Exception ex)
            {
                await AppDialog.Show($"에디터 초기화 오류: {ex.Message}", "error");
            }
        }

        private async void dgNotices_PreviewMouseClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is not DataGrid grid) return;

            var row = ItemsControl.ContainerFromElement(grid, e.OriginalSource as DependencyObject) as DataGridRow;
            if (row?.Item is not NoticeInfo notice) return;

            grid.SelectedItem = notice;
            row.IsSelected = true;

            string escaped = notice.Content.Replace("'", "\\'").Replace("\r", "").Replace("\n", "");
            await wvNoticeEditor.ExecuteScriptAsync($"tinymce.get('editor').setContent('{escaped}')");

            Console.WriteLine($"[DEBUG] 공지내용 로드됨: {notice.Title}");
        }
        #endregion

        #region 유틸
        private void ShowLoading(bool isLoading)
        {
            LoadingOverlay.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
        }
        #endregion

        private void InitTray()
        {
            _notifyIcon = new NotifyIcon
            {
                Icon = new System.Drawing.Icon("ztos.ico"), // 아이콘 경로
                Visible = true,
                Text = "ZTO 메신저서버"
            };

            var menu = new ContextMenuStrip();
            menu.Items.Add("보기", null, (s, e) => ShowMainWindow());
            menu.Items.Add("종료", null, (s, e) => ExitApp());
            _notifyIcon.ContextMenuStrip = menu;

            _notifyIcon.DoubleClick += (s, e) => ShowMainWindow();
        }

        private void ShowMainWindow()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void ExitApp()
        {
            _isExit = true;
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            System.Windows.Application.Current.Shutdown();
        }

        protected override void OnStateChanged(EventArgs e)
        {
            base.OnStateChanged(e);
            if (WindowState == WindowState.Minimized)
            {
                Hide();
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExit)
            {
                e.Cancel = true;
                Hide();
                _notifyIcon?.ShowBalloonTip(1000, "ZTO 메신저서버", "트레이로 최소화되었습니다.", ToolTipIcon.Info);
                return;
            }

            _notifyIcon?.Dispose();
            _notifyIcon = null;

            base.OnClosing(e);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            // ✅ 닫기 버튼 눌러도 실제 종료하지 않고 트레이로 숨김
            Hide();

            _notifyIcon?.ShowBalloonTip(
                1000,
                "ZTO 메신저서버",
                "트레이로 최소화되었습니다.",
                ToolTipIcon.Info
            );
        }

        private async void BtnAddUser_Click(object sender, RoutedEventArgs e)
        {
            // 필수값 체크
            if (string.IsNullOrWhiteSpace(txtUserId.Text) ||
                string.IsNullOrWhiteSpace(txtUserName.Text)
                //|| string.IsNullOrWhiteSpace(txtPassword.Password)
                )
            {
                //MessageBox.Show("사용자 ID, 이름, 비밀번호는 필수 입력입니다.", "등록 오류", MessageBoxButton.OK, MessageBoxImage.Warning);
                await AppDialog.Show($"사용자 ID, 이름은 필수 입력입니다.", "warning");
                return;
            }

            // 사용자 DTO 생성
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


            var json = JsonConvert.SerializeObject(user);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage res;

            if (_isEditMode)
            {
                // 수정 로직
                res = await _http.PutAsync($"api/admin/updateUser", content);

                if (res.IsSuccessStatusCode)
                    await AppDialog.Show($"사용자 {txtUserId.Text} 수정 완료", "success");
                else
                    await AppDialog.Show($"수정 실패: {res.StatusCode}", "error");
            }
            else
            {
                // 등록 로직
                res = await _http.PostAsync("api/admin/addUser", content);

                if (res.IsSuccessStatusCode)
                    await AppDialog.Show($"사용자 {txtUserId.Text} 등록 완료", "success");
                else
                    await AppDialog.Show($"등록 실패: {res.StatusCode}", "error");
            }

            // 목록 새로고침
            await NotifyUserChanged();
            await LoadUsersAsync();
            ResetUserForm();
        }

        private async void BtnDeleteUser_Click(object sender, RoutedEventArgs e)
        {
            if (dgRegisteredUsers.SelectedItem is UserInfo selectedUser)
            {
                var confirm = await AppDialog.Show($"사용자 {selectedUser.User_Name} ({selectedUser.User_Id})를 삭제하시겠습니까?", "warning", confirm: true);
                if (confirm == true)
                {
                    // TODO: 삭제 API 호출
                    _registeredUsers.Remove(selectedUser);
                    await AppDialog.Show("삭제 완료", "success");
                    ResetUserForm();
                    await LoadUsersAsync();
                }
            }
            else
            {
                await AppDialog.Show("삭제할 사용자를 선택하세요.", "warning");
            }
        }

        private void BtnResetForm_Click(object sender, RoutedEventArgs e)
        {
            ResetUserForm();
        }

        private void dgRegisteredUsers_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgRegisteredUsers.SelectedItem is UserInfo selectedUser)
            {
                // 값 채우기
                txtUserId.Text = selectedUser.User_Id;
                txtUserName.Text = selectedUser.User_Name;
                txtPhone.Text = selectedUser.Phone;
                txtEmail.Text = selectedUser.Email;

                txtHPhone.Text = selectedUser.H_Phone;
                // 부서 ComboBox 설정
                if (!string.IsNullOrEmpty(selectedUser.Dept_Id))
                    cmbDepartment.SelectedValue = selectedUser.Dept_Id;

                if (!string.IsNullOrEmpty(selectedUser.Position_Cd))
                    cmbPosition.SelectedValue = selectedUser.Position_Cd;

                if (!string.IsNullOrEmpty(selectedUser.Title_Cd))
                    cmbTitle.SelectedValue = selectedUser.Title_Cd;

                // 비밀번호는 DB에 해시로 저장되니 일반적으로 표시하지 않음
                //txtPassword.Clear();

                // ✅ 수정 모드 전환
                _isEditMode = true;
                txtUserId.IsReadOnly = true;

                btnSaveUser.Content = "수정";
                btnResetForm.Visibility = Visibility.Visible; // 등록초기화 버튼 표
            }
        }

        public async Task NotifyUserChanged()
        {
            await _connection.InvokeAsync("UserChangedAsync", txtUserId.Text, txtUserName.Text);
        }

        private void ResetUserForm()
        {
            txtUserId.Clear();
            txtUserName.Clear();
            //txtPassword.Clear();
            txtPhone?.Clear();
            txtEmail?.Clear();
            txtHPhone?.Clear();
            cmbDepartment.SelectedIndex = -1;
            cmbPosition.SelectedIndex = -1;
            cmbTitle.SelectedIndex = -1;

            txtUserId.IsReadOnly = false;
            _isEditMode = false;

            btnSaveUser.Content = "등록";
            btnDeleteUser.Visibility = Visibility.Collapsed;
            btnResetForm.Visibility = Visibility.Collapsed;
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
    }
}
