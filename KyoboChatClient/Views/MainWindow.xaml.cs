using KyoboChat.Shared.Dtos;
using KyoboChatClient.Class;
using KyoboChatClient.Helper;
using KyoboChatClient.Helpers;
using KyoboChatClient.Models;
using KyoboChatClient.Views;
using MahApps.Metro.Controls;
using Microsoft.AspNetCore.SignalR.Client;
using Newtonsoft.Json;
using System.Collections.ObjectModel;
using System.Data.Common;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace KyoboChatClient
{
    public partial class MainWindow : MetroWindow
    {
        //private readonly HttpClient _http;

        private readonly string _currentUserId;

        private readonly ObservableCollection<ChatRoom> _rooms = new();
        private readonly ObservableCollection<NoteDto> _receivedNotes = new();
        private readonly ObservableCollection<NoteDto> _sentNotes = new();
        private readonly ObservableCollection<Notice> _receivedNotice = new();

        private bool _isLeftCollapsed = false;
        private bool _isRightCollapsed = false;
        private bool _isSidebarCollapsed = false;

        private const double SidebarWidth = 60;
        private const double LeftPanelWidth = 340;
        private const double RightPanelWidth = 360;
        private const double CenterPanelWidth = 440;

        private readonly NotifyIcon _notifyIcon;

        //private RemoteSupportWindow? _remoteWindow;
        private SolidColorBrush _statusBrush;

        private bool _showOnlyFavorite = false;
        private bool _showOnlySentFavorite = false;

        public MainWindow(string currentUserId)
        {
            InitializeComponent();
            
            this.Width = SidebarWidth + LeftPanelWidth + CenterPanelWidth + RightPanelWidth;

            // ✅ Ellipse Fill을 애니메이션 가능한 브러시로 설정
            _statusBrush = new SolidColorBrush(Colors.Red);
            ServerStatusIndicator.Fill = _statusBrush;

            //RemoteSignalRService.Instance.OnStatusLog += UpdateServerStatus;

            SignalRService.Instance.OnStatusLog += UpdateServerStatus;

            _currentUserId = currentUserId;

            //TxtLoginInfo.Text = $"{Global.CurrentUserId} / {Global.CurrentUserName}";
            UpdateLoginInfo();

            //_http = HttpClientFactory.Create();

            // ✅ 리스트 바인딩
            ChatRoomList.ItemsSource = _rooms;
            ReceivedNotesList.ItemsSource = _receivedNotes;
            SentNotesList.ItemsSource = _sentNotes;
            NoticeList.ItemsSource = _receivedNotice;

            Loaded += async (s, e) =>
            {
                await LoadNoticesAsync();
                await LoadChatRoomsAsync();

                await JoinAllRoomsAsync();

                await LoadReceivedNotesAsync();
                await LoadSentNotesAsync();

                // ✅ SignalR 연결 확인
                var connection = SignalRService.Instance.Connection;
                if (connection == null || connection.State != HubConnectionState.Connected)
                {
                    await this.ShowAppMessageAsync("경고", "SignalR 서버에 연결되지 않았습니다.", "warning");
                    return;
                }

                // ✅ 방 갱신 이벤트
                SignalRService.Instance.RegisterRoomUpdatedHandler(async (roomId) =>
                {
                    await Dispatcher.InvokeAsync(async () =>
                    {
                        //var res = await _http.GetAsync($"api/chat/searchroom/{roomId}");
                        var res = await HttpClientHelper.GetAsync($"api/chat/searchroom/{roomId}");
                        if (!res.IsSuccessStatusCode) return;

                        var roomJson = await res.Content.ReadAsStringAsync();
                        var room = JsonConvert.DeserializeObject<ChatRoom>(roomJson);
                        if (room != null && !string.IsNullOrEmpty(room.Room_Name))
                        {
                            var names = room.Room_Name.Split(',')
                                .Select(n => n.Trim())
                                .Where(n => n != Global.CurrentUserName)
                                .ToList();

                            if (names.Count == 0)
                                room.Room_Name = "나";
                            else if (names.Count > 3)
                                //room.Room_Name = $"{string.Join(", ", names.Take(3))} 외 {names.Count - 3}명과의 채팅방";
                                room.Room_Name = $"{string.Join(", ", names.Take(3))} 외 {names.Count - 3}명";
                            else
                                //room.Room_Name = string.Join(", ", names) + "과의 채팅방";
                                room.Room_Name = string.Join(", ", names);

                            // ✅ 새 방이면 그룹 Join
                            var conn = SignalRService.Instance.Connection;
                            if (conn != null && conn.State == HubConnectionState.Connected)
                            {
                                await conn.InvokeAsync("JoinRoom", room.Room_Id, Global.CurrentUserId);
                                Console.WriteLine($"✅ Joined new room {room.Room_Id}");
                            }
                        }

                        AddChatRoom(room, openIfNotExists: false);
                    });
                });

                // ✅ 쪽지 수신 이벤트
                SignalRService.Instance.NoteReceivedHandler(async (note) =>
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        _receivedNotes.Insert(0, note);

                        var mainWin = System.Windows.Application.Current.Windows
                            .OfType<MainWindow>()
                            .FirstOrDefault(w => w.IsVisible && w.WindowState != WindowState.Minimized);

                        if (mainWin != null)
                        {
                            mainWin.Activate();
                            var newWin = new NoteDetailWindow(note.Note_Id, "receive") { Owner = this };
                            newWin.ShowDialog();
                        }
                        else
                        {
                            //NotificationHelper.ShowToast("📩 [메신저] 새 쪽지 수신", note.Title);
                            _ = NotificationHelper.ShowConfirmToast("📩 [메신저] 새 쪽지 수신", note.Title, () =>
                            {
                                var newWin = new NoteDetailWindow(note.Note_Id, "receive");
                                newWin.ShowDialog();
                            });
                        }
                    });
                });

                // ✅ 공지 수신 이벤트
                SignalRService.Instance.NoticeReceivedHandler(async (notice) =>
                {
                    await Dispatcher.InvokeAsync(() =>
                    {
                        _receivedNotice.Insert(0, notice);

                        var mainWin = System.Windows.Application.Current.Windows
                            .OfType<MainWindow>()
                            .FirstOrDefault(w => w.IsVisible && w.WindowState != WindowState.Minimized);

                        if (mainWin != null)
                        {
                            mainWin.Activate();
                            var newWin = new NoticeDetailWindow(notice) { Owner = this };
                            newWin.ShowDialog();
                        }
                        else
                        {
                            // ✅ 알림 클릭 시 MainWindow만 복원
                            //NotificationHelper.ShowConfirmToast("📢 [메신저] 새 공지 수신", notice.Title, null);

                            // 새 쪽지 수신 알림 → 클릭하면 MainWindow + 쪽지창 열기
                            _ = NotificationHelper.ShowConfirmToast("📩 [메신저] 새 공지 수신", notice.Title, () =>
                            {
                                var noteWin = new NoticeDetailWindow(notice);
                                noteWin.ShowDialog();
                            });
                        }
                    });
                });

                // ====================================================================
                // ✅ Agent 쪽 : 원격지원 요청 수신
                // ====================================================================
                //RemoteSignalRService.Instance.OnConsentRequested += async (sessionId, req) =>
                //{
                //    try
                //    {
                //        await Dispatcher.InvokeAsync(async () =>
                //        {
                //            // 💬 수락 여부 확인
                //            bool accepted = await AppDialog.Show(
                //                $"{req.HelperName} 님이 원격지원을 요청했습니다.\n수락하시겠습니까?",
                //                "question", confirm: true) == true;

                //            // 💬 서버로 응답 전송
                //            var res = new ConsentResult(
                //                sessionId,
                //                accepted,
                //                accepted ? "" : "사용자 거절",
                //                req.HelperId,        // 요청자 ID
                //                Global.CurrentUserId // 응답자 ID (Agent)
                //            );
                //            await RemoteSignalRService.Instance.SendConsent(res);

                //            if (accepted)
                //            {
                //                // 이미 동일 세션창이 열려 있으면 재생성 안 함
                //                var existing = System.Windows.Application.Current.Windows
                //                    .OfType<RemoteStatusWindow>()
                //                    .FirstOrDefault(w => w.SessionId == sessionId);

                //                if (existing == null)
                //                {
                //                    var statusWin = new RemoteStatusWindow(sessionId);
                //                    statusWin.Show();
                //                }
                //            }
                //        });
                //    }
                //    catch (Exception ex)
                //    {
                //        await Dispatcher.InvokeAsync(() =>
                //            AppDialog.Show($"원격지원 요청 처리 중 오류 발생\n{ex.Message}", "error"));
                //    }
                //};


                //// ====================================================================
                //// ✅ Helper 쪽 : Agent의 수락/거절 응답 수신
                //// ====================================================================
                //RemoteSignalRService.Instance.OnConsentResult += async (result) =>
                //{
                //    try
                //    {
                //        await Dispatcher.InvokeAsync(async () =>
                //        {
                //            var existingWin = System.Windows.Application.Current.Windows
                //                .OfType<RemoteSupportWindow>()
                //                .FirstOrDefault(w => w.SessionId == result.SessionId);

                //            if (result.Accepted)
                //            {
                //                // 연결 상태 업데이트
                //                existingWin?.UpdateStatus("수락됨 — 연결 중", Brushes.LightGreen);
                //            }
                //            else
                //            {
                //                // 거절 시 창 닫기 + 안내
                //                existingWin?.Close();
                //                await AppDialog.Show(
                //                    $"상대방이 원격지원을 거절했습니다.\n사유: {result.Reason}",
                //                    "warning");
                //            }
                //        });
                //    }
                //    catch (Exception ex)
                //    {
                //        await Dispatcher.InvokeAsync(() =>
                //            AppDialog.Show($"응답 처리 중 오류: {ex.Message}", "error"));
                //    }
                //};


                //// ====================================================================
                //// ✅ Helper 쪽 : Agent 입력(마우스/키보드) 이벤트 수신
                //// ====================================================================
                //RemoteSignalRService.Instance.OnInput += async (input) =>
                //{
                //    try
                //    {
                //        Dispatcher.Invoke(() =>
                //        {
                //            if (_remoteWindow != null && !_remoteWindow.IsAgent)
                //            {
                //                _remoteWindow.HandleRemoteInput(input);
                //            }
                //        });
                //    }
                //    catch (Exception ex)
                //    {
                //        await Dispatcher.InvokeAsync(() =>
                //            AppDialog.Show($"입력 이벤트 처리 오류: {ex.Message}", "error"));
                //    }
                //};

                //RemoteSignalRService.Instance.OnSessionClosed += async (sessionId) =>
                //{
                //    await Dispatcher.InvokeAsync(async () =>
                //    {
                //        // 1️. Agent의 상태창 닫기
                //        var statusWin = System.Windows.Application.Current.Windows
                //            .OfType<RemoteStatusWindow>()
                //            .FirstOrDefault(w => w.SessionId == sessionId);

                //        if (statusWin != null && statusWin.IsLoaded)
                //        {
                //            statusWin.Dispatcher.Invoke(() =>
                //            {
                //                statusWin.Close(); // ✅ 이제 Window_Closing 정상 작동
                //            });
                //        }

                //        // 2. Helper의 원격지원 창 닫기
                //        var supportWin = System.Windows.Application.Current.Windows
                //            .OfType<RemoteSupportWindow>()
                //            .FirstOrDefault(w => w.SessionId == sessionId);

                //        if (supportWin != null && supportWin.IsLoaded)
                //        {
                //            supportWin.Dispatcher.Invoke(() =>
                //            {
                //                supportWin.Close(); // ✅ 이제 Window_Closing 정상 작동
                //            });
                //        }

                //        // 3️. 공통 알림 표시
                //        await AppDialog.Show("원격지원이 종료되었습니다.", "Info");
                //    });
                //};

                //connection.On<ChatMessage>("ReceiveMessage", async (msg) =>
                //{
                //    // 🔹 전역 Dispatcher는 사용하지 않고, 필요 시 창 개별 Dispatcher 사용
                //    await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                //    {
                //        // 🔹 이미 열린 ChatWindow 있는지 확인
                //        var openChat = System.Windows.Application.Current.Windows
                //            .OfType<ChatWindow>()
                //            .FirstOrDefault(w => w.RoomId == msg.Room_Id);

                //        if (openChat != null)
                //        {
                //            // ✅ 반드시 해당 창의 Dispatcher를 사용해야 UI 혼선 방지
                //            await openChat.Dispatcher.InvokeAsync(() =>
                //            {
                //                try
                //                {
                //                    if (openChat.WindowState == WindowState.Minimized)
                //                        openChat.WindowState = WindowState.Normal;

                //                    // ✅ Activate() 전에 Topmost = true/false 토글로 z-order 보장
                //                    if (!openChat.IsActive)
                //                    {
                //                        openChat.Topmost = true;
                //                        openChat.Activate();
                //                        openChat.Topmost = false;
                //                    }

                //                    // ✅ 이미 열린 창이므로 메시지는 ChatWindow 내부에서 처리되도록 종료
                //                }
                //                catch (Exception ex)
                //                {
                //                    Console.WriteLine($"[ReceiveMessage] UI update error: {ex.Message}");
                //                }
                //            });

                //            return;
                //        }

                //        // 🔹 방 정보 찾기
                //        var rooms = ChatRoomList.ItemsSource as IEnumerable<ChatRoom>;
                //        if (rooms == null)
                //        {
                //            await Task.Delay(300); // UI 로딩 중이면 잠시 대기
                //            rooms = ChatRoomList.ItemsSource as IEnumerable<ChatRoom>;
                //        }
                //        if (rooms == null) return;

                //        var room = rooms.FirstOrDefault(r => r.Room_Id == msg.Room_Id);
                //        if (room == null) return;

                //        // ✅ 새로운 ChatWindow 생성
                //        var newChatWin = new ChatWindow(room, _currentUserId)
                //        {
                //            ShowInTaskbar = true,
                //            ShowActivated = true,
                //            Topmost = false,
                //            WindowStartupLocation = WindowStartupLocation.CenterScreen
                //        };

                //        newChatWin.Show();

                //        // ✅ 메시지 표시
                //        newChatWin.Messages.Add(msg);

                //        // ✅ 방 참여 (비동기)
                //        _ = newChatWin.JoinRoomAsync();

                //        // ✅ 시각적 알림
                //        Util.Flash(newChatWin, count: 3);
                //    });
                //});
                SignalRService.Instance.OnRunRustDesknHandler(async (helperId, pin) =>
                {
                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                    {
                        try
                        {
                            string _ip = Settings.Default.SavedConnectIp;

                            // ✅ 1️⃣ RustDesk 서버 설정 자동 적용 (포트 포함)
                            RustDeskHelper.ApplyServerConfig($"{_ip}:21115", $"{_ip}:21116");

                            // ✅ 2️⃣ 설정파일이 실제로 기록되도록 약간 대기
                            await Task.Delay(500);

                            // ✅ 3️⃣ RustDesk 실행 파일 경로 확인
                            string rustdeskExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rustdesk-1.4.3-x86_64.exe");
                            if (!File.Exists(rustdeskExe))
                            {
                                NotificationHelper.ShowToast("⚠️ RustDesk 실행 실패", "rustdesk.exe 파일이 없습니다.", "error");
                                return;
                            }

                            // ✅ 4️⃣ RustDesk 실행 (이미 실행 중이면 건너뜀)
                            if (!Process.GetProcessesByName("rustdesk").Any())
                            {
                                var psi = new ProcessStartInfo
                                {
                                    FileName = rustdeskExe,
                                    WorkingDirectory = Path.GetDirectoryName(rustdeskExe),
                                    UseShellExecute = false,
                                    CreateNoWindow = false
                                };
                                Process.Start(psi);
                                await Task.Delay(1000); // 실행 완료 대기
                            }

                            // ✅ 5️⃣ 사용자에게 알림 표시
                            _ = NotificationHelper.ShowConfirmToast(
                                "🖥️ 원격지원 요청",
                                                                 $"도움 요청자가 접속을 시도 중입니다.\nPIN: {pin}",
                                () =>
                                {
                                    // ✅ 사용자가 '수락' 클릭 시 RustDesk 연결 트리거
                                    Process.Start(new ProcessStartInfo
                                    {
                                        FileName = $"rustdesk://{helperId}?password={pin}",
                                        UseShellExecute = true
                                    });
                                });
                        }
                        catch (Exception ex)
                        {
                            NotificationHelper.ShowToast("❌ 원격지원 오류", ex.Message, "error");
                        }
                    });
                });

                            // ✅ SignalR ReceiveMessage 수신 이벤트 등록
                //connection.On<ChatMessage>("ReceiveMessage", async (msg) =>
                SignalRService.Instance.ReceiveMessageHandler(async (msg) =>
                {
                    await Dispatcher.InvokeAsync(async () =>
                    {
                        try
                        {
                            // ============================================================
                            // 1️⃣ 이미지 메시지 캐시 처리
                            // ============================================================
                            //if (msg.IsImage && msg.File_Id.HasValue)
                            //{
                            //    try
                            //    {
                            //        // 공용 캐시 경로: C:\ProgramData\ZtoChatClient\uploads\cache\{RoomId}
                            //        string cacheDir = Path.Combine(
                            //            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                            //            "ZtoChatClient", "uploads", "cache", msg.Room_Id);
                            //        Directory.CreateDirectory(cacheDir);

                            //        string localPath = Path.Combine(cacheDir, $"{msg.File_Id}_{msg.File_Name}");

                            //        if (File.Exists(localPath))
                            //        {
                            //            // ✅ 이미 캐시된 이미지 사용
                            //            msg.ImagePath = localPath;
                            //        }
                            //        else
                            //        {
                            //            // ✅ 서버에서 다운로드 (JWT 인증 포함)
                            //            string downloadUrl = $"{Settings.Default.BaseUrl}api/file/download/{msg.File_Id}";
                            //            using var client = new HttpClient();

                            //            if (!string.IsNullOrEmpty(Global.JwtToken))
                            //            {
                            //                client.DefaultRequestHeaders.Authorization =
                            //                    new AuthenticationHeaderValue("Bearer", Global.JwtToken);
                            //            }

                            //            var bytes = await client.GetByteArrayAsync(downloadUrl);
                            //            await File.WriteAllBytesAsync(localPath, bytes);
                            //            msg.ImagePath = localPath;
                            //        }
                            //    }
                            //    catch (Exception ex)
                            //    {
                            //        Debug.WriteLine($"❌ 이미지 다운로드 실패: {ex.Message}");
                            //        msg.ImagePath = null;
                            //    }
                            //}

                            // ============================================================
                            // 2️⃣ 이미 열린 ChatWindow 찾기
                            // ============================================================
                            var openChat = System.Windows.Application.Current.Windows
                                .OfType<ChatWindow>()
                                .FirstOrDefault(w => w.RoomId == msg.Room_Id);

                            if (openChat != null)
                            {
                                // ✅ 이미 열려 있는 창 → 메시지만 추가
                                openChat.AddIncomingMessage(msg);

                                // 최소화되어 있으면 복원
                                if (openChat.WindowState == WindowState.Minimized)
                                    openChat.WindowState = WindowState.Normal;

                                // 포커스 부여
                                if (!openChat.IsActive)
                                {
                                    openChat.Topmost = true;
                                    openChat.Activate();
                                    openChat.Topmost = false;
                                }

                                Util.Flash(openChat, count: 3);
                                return;
                            }

                            // ============================================================
                            // 3️⃣ 채팅창이 열려있지 않은 경우 → 새 창 생성
                            // ============================================================
                            var room = _rooms.FirstOrDefault(r => r.Room_Id == msg.Room_Id);
                            if (room == null)
                                return;

                            var newChat = new ChatWindow(room, _currentUserId)
                            {
                                ShowInTaskbar = true,
                                WindowStartupLocation = WindowStartupLocation.CenterScreen
                            };

                            newChat.Show();
                            newChat.AddIncomingMessage(msg);
                            _ = newChat.JoinRoomAsync();

                            Util.Flash(newChat, count: 3);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"[ReceiveMessage Error] {ex.Message}");
                        }
                    });
                });

                // ✅ 서버 셧다운
                //SignalRService.Instance.ServerShutdownHandler(async (msg) =>
                //{
                //    Console.WriteLine("⚠️ 서버 종료 알림 수신");
                //    await SignalRService.Instance.DisposeConnectionAsync();

                //    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                //    {
                //        Global.LogoutAndShowLoginWindow();
                //        //MessageBox.Show(msg, "서버 종료", MessageBoxButton.OK, MessageBoxImage.Warning);
                //    });
                //});
            };

            // ✅ 트레이 아이콘
            _notifyIcon = new NotifyIcon
            {
                Icon = new System.Drawing.Icon("Assets/Icons/ztoc.ico"),
                Text = "Kyobo Chat",
                Visible = false
            };

            var contextMenu = new ContextMenuStrip();
            contextMenu.Items.Add("보기", null, (s, e) =>
            {
                this.Show();
                this.WindowState = WindowState.Normal;
                _notifyIcon.Visible = false;
            });
            contextMenu.Items.Add("종료", null, (s, e) =>
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();
                System.Windows.Application.Current.Shutdown();
            });
            _notifyIcon.ContextMenuStrip = contextMenu;

            // ✅ 트레이 아이콘 더블클릭 시 창 열기
            _notifyIcon.MouseDoubleClick += (s, e) =>
            {
                if (e is System.Windows.Forms.MouseEventArgs me && me.Button == MouseButtons.Left) // 왼쪽 버튼 더블클릭만
                {
                    this.Show();
                    this.WindowState = WindowState.Normal;
                    this.Activate();
                    _notifyIcon.Visible = false;
                }
            };
        }

        public string CurrentUserId => _currentUserId;

        public void UpdateLoginInfo()
        {
            TxtLoginInfo.Text = $"{Global.CurrentUserId} / {Global.CurrentUserName}";
        }

        // ================= 채팅방 목록 =================
        private async Task LoadChatRoomsAsync()
        {
            try
            {
                _rooms.Clear();

                //var res = await _http.GetAsync($"api/chat/rooms/{_currentUserId}");
                var res = await HttpClientHelper.GetAsync($"api/chat/rooms/{_currentUserId}");
                if (!res.IsSuccessStatusCode) return;

                var json = await res.Content.ReadAsStringAsync();
                var rooms = JsonConvert.DeserializeObject<List<ChatRoom>>(json);

                foreach (var r in rooms)
                {
                    if (!string.IsNullOrEmpty(r.Room_Name))
                    {
                        var names = r.Room_Name.Split(',')
                            .Select(n => n.Trim())
                            .Where(n => n != Global.CurrentUserName)
                            .ToList();

                        if (names.Count == 0)
                            r.Room_Name = "나";
                        else if (names.Count > 3)
                            //r.Room_Name = $"{string.Join(", ", names.Take(3))} 외 {names.Count - 3}명과의 채팅방";
                            r.Room_Name = $"{string.Join(", ", names.Take(3))} 외 {names.Count - 3}";
                        else
                            //r.Room_Name = string.Join(", ", names) + "과의 채팅방";
                            r.Room_Name = string.Join(", ", names);
                    }

                    _rooms.Add(r);
                }
            }
            catch (Exception ex)
            {
                await this.ShowAppMessageAsync($"채팅방 불러오기 오류: {ex.Message}", "error");
            }
        }

        private void ChatRoomList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ChatRoomList.SelectedItem is ChatRoom room)
                AddChatRoom(room, openIfNotExists: true); // ✅ 반드시 true로 전달
        }

        public void AddChatRoom(ChatRoom room, bool openIfNotExists = false)
        {
            var existing = _rooms.FirstOrDefault(r => r.Room_Id == room.Room_Id);
            if (existing == null)
            {
                _rooms.Add(room);
                existing = room;
            }

            bool isAlreadyOpen = false;

            foreach (Window w in System.Windows.Application.Current.Windows)
            {
                if (w is ChatWindow chatWin && chatWin.RoomId == existing.Room_Id)
                {
                    // 이미 열려 있는 경우
                    if (chatWin.WindowState == WindowState.Minimized)
                        chatWin.WindowState = WindowState.Normal;

                    chatWin.Activate();  // 창을 앞으로 가져오기
                    isAlreadyOpen = true;
                    break;
                }
            }

            if (!isAlreadyOpen && openIfNotExists)
            {
                // ✅ 새 창 생성
                var newChatWin = new ChatWindow(existing, _currentUserId)
                {
                    Owner = this,
                    ShowActivated = false, // 포커스 안 줌
                };
                newChatWin.Show();

                // ✅ 작업 표시줄 아이콘 깜빡이기
                Util.Flash(newChatWin, count: 8);

                _ = newChatWin.JoinRoomAsync();
            }
        }

        // ================= 쪽지 목록 =================
        private int _receivedPage = 0;
        private const int ReceivedPageSize = 30;
        private bool _isLoadingReceivedNotes = false;

        private async Task LoadReceivedNotesAsync(bool isMore = false)
        {
            if (_isLoadingReceivedNotes) return;
            _isLoadingReceivedNotes = true;

            try
            {
                //var res = await _http.GetAsync(
                //    $"api/note/received/{_currentUserId}?page={_receivedPage}&limit={ReceivedPageSize}");
                var res = await HttpClientHelper.GetAsync(
                    $"api/note/received/{_currentUserId}?page={_receivedPage}&limit={ReceivedPageSize}");

                if (!res.IsSuccessStatusCode) return;

                var json = await res.Content.ReadAsStringAsync();
                var notes = JsonConvert.DeserializeObject<List<NoteDto>>(json);

                if (notes == null || notes.Count == 0)
                {
                    if (_receivedPage != 0 || isMore)
                        await this.ShowAppMessageAsync("알림", "더 이상 불러올 받은 쪽지가 없습니다.", "warning");
                    return;
                }

                if (!isMore) _receivedNotes.Clear();
                foreach (var n in notes) _receivedNotes.Add(n);

                _receivedPage++;
            }
            catch (Exception ex)
            {
                await this.ShowAppMessageAsync($"받은 쪽지 불러오기 오류: {ex.Message}", "error");
            }
            finally
            {
                _isLoadingReceivedNotes = false;
            }
        }

        private async void BtnMoreReceivedNotes_Click(object sender, RoutedEventArgs e)
            => await LoadReceivedNotesAsync(isMore: true);

        private int _sentPage = 0;
        private const int SentPageSize = 30;
        private bool _isLoadingSentNotes = false;

        public async Task LoadSentNotesAsync(bool isMore = false)
        {
            if (!isMore) _sentPage = 0;
            if (_isLoadingSentNotes) return;
            _isLoadingSentNotes = true;

            try
            {
                //var res = await _http.GetAsync(
                //    $"api/note/sent/{_currentUserId}?page={_sentPage}&limit={SentPageSize}");
                var res = await HttpClientHelper.GetAsync(
                    $"api/note/sent/{_currentUserId}?page={_sentPage}&limit={SentPageSize}");
                if (!res.IsSuccessStatusCode) return;

                var json = await res.Content.ReadAsStringAsync();
                var notes = JsonConvert.DeserializeObject<List<NoteDto>>(json);

                if (notes == null || notes.Count == 0)
                {
                    if (_sentPage != 0 || isMore)
                        await this.ShowAppMessageAsync("알림", "더 이상 불러올 보낸 쪽지가 없습니다.", "warning");
                    return;
                }

                if (!isMore) _sentNotes.Clear();
                foreach (var n in notes) _sentNotes.Add(n);

                _sentPage++;
            }
            catch (Exception ex)
            {
                await this.ShowAppMessageAsync($"보낸 쪽지 불러오기 오류: {ex.Message}", "error");
            }
            finally
            {
                _isLoadingSentNotes = false;
            }
        }

        private async Task JoinAllRoomsAsync()
        {
            var connection = SignalRService.Instance.Connection;
            if (connection == null || connection.State != HubConnectionState.Connected)
                return;

            var rooms = _rooms.ToList();
            foreach (var r in rooms)
            {
                try
                {
                    await connection.InvokeAsync("JoinRoom", r.Room_Id, _currentUserId);
                    Console.WriteLine($"✅ Joined room: {r.Room_Id}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"⚠️ JoinRoom failed for {r.Room_Id}: {ex.Message}");
                }
            }
        }


        private async void BtnMoreSentNotes_Click(object sender, RoutedEventArgs e)
            => await LoadSentNotesAsync(isMore: true);

        private void ReceivedNotesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ReceivedNotesList.SelectedItem is NoteDto note)
            {
                var win = new NoteDetailWindow(note.Note_Id, "receive") { Owner = this };
                win.ShowDialog();
                note.IsRead = true;
            }
        }

        private void SentNotesList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (SentNotesList.SelectedItem is NoteDto note)
            {
                var win = new NoteDetailWindow(note.Note_Id, "sent") { Owner = this };
                win.ShowDialog();
            }
        }

        // ================= 공지 목록 =================
        private int _page = 0;
        private const int PageSize = 5;
        private bool _isLoadingNotices = false;

        private async void BtnNoticeMore_Click(object sender, RoutedEventArgs e)
            => await LoadNoticesAsync(true);

        private async Task LoadNoticesAsync(bool fg = false)
        {
            if (_isLoadingNotices) return;
            _isLoadingNotices = true;

            try
            {
                //var res = await _http.GetAsync($"api/notice/list?page={_page}&limit={PageSize}");
                var res = await HttpClientHelper.GetAsync($"api/notice/list?page={_page}&limit={PageSize}");
                if (!res.IsSuccessStatusCode) return;

                var json = await res.Content.ReadAsStringAsync();
                var notices = JsonConvert.DeserializeObject<List<Notice>>(json);

                if (notices == null || notices.Count == 0)
                {
                    if (_page != 0 || fg)
                        await this.ShowAppMessageAsync("알림", "더 이상 불러올 공지사항이 없습니다.", "warning");
                    return;
                }

                foreach (var n in notices)
                    _receivedNotice.Add(n);

                _page++;
            }
            catch (Exception ex)
            {
                await this.ShowAppMessageAsync($"공지사항 불러오기 오류: {ex.Message}", "error");
            }
            finally
            {
                _isLoadingNotices = false;
            }
        }

        private void NoticeList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (NoticeList.SelectedItem is Notice notice)
            {
                var detailWindow = new NoticeDetailWindow(notice) { Owner = this };
                detailWindow.ShowDialog();
            }
        }

        // ================= 토글 버튼 =================
        private void ToggleLeft_Click(object sender, RoutedEventArgs e)
        {
            var anim = new Helper.GridLengthAnimation
            {
                From = _isLeftCollapsed ? new GridLength(0) : new GridLength(LeftPanelWidth),
                To = _isLeftCollapsed ? new GridLength(LeftPanelWidth) : new GridLength(0),
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            LeftColumn.BeginAnimation(ColumnDefinition.WidthProperty, anim);

            // 창 크기 애니메이션 (Width 직접 줄이려면 DoubleAnimation)
            var winAnim = new DoubleAnimation
            {
                From = this.Width,
                To = this.Width + (_isLeftCollapsed ? LeftPanelWidth : -LeftPanelWidth),
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            this.BeginAnimation(Window.WidthProperty, winAnim);

            _isLeftCollapsed = !_isLeftCollapsed;
        }

        private void ToggleRight_Click(object sender, RoutedEventArgs e)
        {
            var anim = new Helper.GridLengthAnimation
            {
                From = _isRightCollapsed ? new GridLength(0) : new GridLength(RightPanelWidth),
                To = _isRightCollapsed ? new GridLength(RightPanelWidth) : new GridLength(0),
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            RightColumn.BeginAnimation(ColumnDefinition.WidthProperty, anim);

            var winAnim = new DoubleAnimation
            {
                From = this.Width,
                To = this.Width + (_isRightCollapsed ? RightPanelWidth : -RightPanelWidth),
                Duration = TimeSpan.FromMilliseconds(300),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };
            this.BeginAnimation(Window.WidthProperty, winAnim);

            _isRightCollapsed = !_isRightCollapsed;
        }

        // ================= 창 이동/종료 =================
        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                this.DragMove();
        }

        private void BtnCloseToTray_Click(object sender, RoutedEventArgs e)
        {
            this.Hide();
            _notifyIcon.Visible = true;
        }

        protected override async void OnClosed(EventArgs e)
        {
            try
            {
                _notifyIcon.Visible = false;
                _notifyIcon.Dispose();

                // 🔹 모든 ChatWindow 닫기
                foreach (var win in System.Windows.Application.Current.Windows.OfType<ChatWindow>().ToList())
                {
                    win.Close();
                }

                // 🔹 SignalR 연결 정리
                var connection = SignalRService.Instance.Connection;
                if (connection != null)
                {
                    if (connection.State == HubConnectionState.Connected)
                        await connection.StopAsync();

                    await connection.DisposeAsync();
                    Console.WriteLine("✅ SignalR 정상 종료됨");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SignalR 종료 오류] {ex.Message}");
            }
            finally
            {
                base.OnClosed(e);
            }
        }

        private async void DeleteRoom_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.Controls.Button btn && btn.Tag is ChatRoom room)
            {
                //bool confirmed = await this.ShowConfirmAsync(
                //                   "방 삭제 확인",
                //    $"{room.Room_Name} 방을 삭제하시겠습니까?",
                //    "warning");

                // 경고창 - 예/아니오
                var confirmed = await AppDialog.Show($"{room.Room_Name} 방을 삭제하시겠습니까?", "warning", confirm: true);

                //if (confirmed)
                if (confirmed == true)
                {
                    try
                    {
                        var connection = SignalRService.Instance.Connection;
                        if (connection == null || connection.State != HubConnectionState.Connected)
                        {
                            await this.ShowAppMessageAsync("경고", "SignalR 서버와 연결되어 있지 않습니다.", "warning");
                            return;
                        }

                        await connection.InvokeAsync("DeleteRoom", room.Room_Id, Global.CurrentUserId, Global.CurrentUserName);

                        _rooms.Remove(room);

                        await AppDialog.Show($"방을 삭제했습니다", "success");
                    }
                    catch (Exception ex)
                    {
                        await this.ShowAppMessageAsync("경고", $"방 삭제 오류: {ex.Message}", "warning");
                    }
                }
            }
        }

        private async void MoreTabButton_Click(object sender, RoutedEventArgs e)
        {
            var selectedTab = NoteTabControl.SelectedItem as TabItem;
            if (selectedTab == null) return;

            string header = selectedTab.Header?.ToString();

            if (header == "받은 쪽지")
                await LoadReceivedNotesAsync(isMore: true);
            else if (header == "보낸 쪽지")
                await LoadSentNotesAsync(isMore: true);
        }

        //private async void BtnReceivedSearch_Click(object sender, RoutedEventArgs e)
        //{
        //    string searchType = (ReceivedSearchType.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        //    string keyword = ReceivedSearchText.Text?.Trim();

        //    if (string.IsNullOrEmpty(keyword))
        //    {
        //        //await this.ShowAppMessageAsync("경고", "검색어를 입력하세요.", "warning");
        //        _receivedNotes.Clear();
        //        _receivedPage = 0;
        //        await LoadReceivedNotesAsync();

        //        return;
        //    }

        //    var SearchCriteria = new
        //    {
        //        UserId = Global.CurrentUserId,
        //        UserName = Global.CurrentUserName,
        //        Type = searchType,
        //        Keyword = keyword
        //    };

        //    //var json = JsonConvert.SerializeObject(SearchCriteria);
        //    //var content = new StringContent(json, Encoding.UTF8, "application/json");

        //    //var res = await _http.PostAsync($"api/note/receivedCriteria", content);
        //    var res = await HttpClientHelper.PostAsync($"api/note/receivedCriteria", SearchCriteria);
        //    if (!res.IsSuccessStatusCode)
        //    {
        //        await this.ShowAppMessageAsync("알림", "검색에러 발생", "error");
        //        return;
        //    }

        //    var json = await res.Content.ReadAsStringAsync();
        //    var notes = JsonConvert.DeserializeObject<List<NoteDto>>(json);

        //    if (notes == null || notes.Count == 0)
        //    {
        //        if (_receivedPage != 0)
        //            await this.ShowAppMessageAsync("알림", "검색 내용의 쪽지가 없습니다.", "warning");
        //        _receivedNotes.Clear();
        //        _receivedPage = 0;
        //        return;
        //    }

        //    _receivedNotes.Clear();
        //    foreach (var n in notes) _receivedNotes.Add(n);
        //}
        private async Task SearchReceivedNotesAsync()
        {
            string searchType = (ReceivedSearchType.SelectedItem as ComboBoxItem)?.Tag?.ToString();
            string keyword = ReceivedSearchText.Text?.Trim();

            if (string.IsNullOrEmpty(keyword) && !_showOnlyFavorite)
            {
                _receivedNotes.Clear();
                _receivedPage = 0;
                await LoadReceivedNotesAsync();
                return;
            }

            var searchCriteria = new
            {
                UserId = Global.CurrentUserId,
                UserName = Global.CurrentUserName,
                Type = searchType,
                Keyword = keyword ?? "",
                FavoriteOnly = _showOnlyFavorite
            };

            var res = await HttpClientHelper.PostAsync("api/note/receivedCriteria", searchCriteria);
            if (!res.IsSuccessStatusCode)
            {
                await this.ShowAppMessageAsync("알림", "검색 오류가 발생했습니다.", "error");
                return;
            }

            var json = await res.Content.ReadAsStringAsync();
            var notes = JsonConvert.DeserializeObject<List<NoteDto>>(json);

            if (notes == null || notes.Count == 0)
            {
                _receivedNotes.Clear();
                _receivedPage = 0;
                await this.ShowAppMessageAsync("알림", "검색된 받은 쪽지가 없습니다.", "warning");
                return;
            }

            if (_showOnlyFavorite)
                notes = notes.Where(n => n.IsFavorite).ToList();

            _receivedNotes.Clear();
            foreach (var n in notes)
                _receivedNotes.Add(n);
        }

        private async void BtnReceivedSearch_Click(object sender, RoutedEventArgs e)
        {
            await SearchReceivedNotesAsync();
        }

        private async void BtnFavoriteFilter_Click(object sender, RoutedEventArgs e)
        {
            _showOnlyFavorite = !_showOnlyFavorite;

            TxtFavoriteFilter.Text = _showOnlyFavorite ? "★" : "☆";
            TxtFavoriteFilter.Foreground = _showOnlyFavorite ? Brushes.Gold : Brushes.Gray;

            // 🔹 await BtnReceivedSearch_Click(null, null); ❌ (안 됨)
            // 🔹 아래처럼 변경 ✅
            await SearchReceivedNotesAsync();
        }

        //private async void BtnSentSearch_Click(object sender, RoutedEventArgs e)
        //{
        //    try
        //    {
        //        // ✅ 1) 검색 조건 및 키워드 추출
        //        string searchType = (SentSearchType.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        //        string keyword = SentSearchText.Text?.Trim();

        //        if (string.IsNullOrEmpty(keyword))
        //        {
        //            //await this.ShowAppMessageAsync("경고", "검색어를 입력하세요.", "warning");
        //            _sentNotes.Clear();
        //            _sentPage = 0;
        //            await LoadSentNotesAsync();
        //            return;
        //        }

        //        // ✅ 2) 검색 요청 데이터 구성
        //        var searchCriteria = new
        //        {
        //            UserId = Global.CurrentUserId,
        //            UserName = Global.CurrentUserName,
        //            Type = searchType,
        //            Keyword = keyword
        //        };

        //        //string json = JsonConvert.SerializeObject(searchCriteria);
        //        //var content = new StringContent(json, Encoding.UTF8, "application/json");

        //        // ✅ 3) 서버 요청 (POST 방식)
        //        //var res = await _http.PostAsync("api/note/sentCriteria", content);
        //        var res = await HttpClientHelper.PostAsync("api/note/sentCriteria", searchCriteria);

        //        if (!res.IsSuccessStatusCode)
        //        {
        //            await this.ShowAppMessageAsync("오류", "검색 중 오류가 발생했습니다.", "error");
        //            return;
        //        }

        //        // ✅ 4) 결과 처리
        //        var json = await res.Content.ReadAsStringAsync();
        //        var notes = JsonConvert.DeserializeObject<List<NoteDto>>(json);

        //        if (notes == null || notes.Count == 0)
        //        {
        //            // ✅ 빈 결과 처리
        //            _sentNotes.Clear();
        //            _sentPage = 0;
        //            await this.ShowAppMessageAsync("알림", "검색 결과가 없습니다.", "warning");
        //            return;
        //        }

        //        _sentNotes.Clear();
        //        foreach (var n in notes) _sentNotes.Add(n);
        //    }
        //    catch (Exception ex)
        //    {
        //        await this.ShowAppMessageAsync("예외 발생", ex.Message, "error");
        //    }
        //}
        private async Task SearchSentNotesAsync()
        {
            try
            {
                string searchType = (SentSearchType.SelectedItem as ComboBoxItem)?.Tag?.ToString();
                string keyword = SentSearchText.Text?.Trim();

                // 🔍 검색어 없고 필터도 꺼져 있으면 전체 조회
                if (string.IsNullOrEmpty(keyword) && !_showOnlySentFavorite)
                {
                    _sentNotes.Clear();
                    _sentPage = 0;
                    await LoadSentNotesAsync();
                    return;
                }

                // ✅ 검색 조건 생성
                var searchCriteria = new
                {
                    UserId = Global.CurrentUserId,
                    UserName = Global.CurrentUserName,
                    Type = searchType,
                    Keyword = keyword ?? "",
                    FavoriteOnly = _showOnlySentFavorite // ⭐ 중요쪽지만 보기 필터
                };

                var res = await HttpClientHelper.PostAsync("api/note/sentCriteria", searchCriteria);
                if (!res.IsSuccessStatusCode)
                {
                    await this.ShowAppMessageAsync("오류", "검색 중 오류가 발생했습니다.", "error");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var notes = JsonConvert.DeserializeObject<List<NoteDto>>(json);

                if (notes == null || notes.Count == 0)
                {
                    _sentNotes.Clear();
                    _sentPage = 0;
                    await this.ShowAppMessageAsync("알림", "검색된 보낸 쪽지가 없습니다.", "warning");
                    return;
                }

                // ⭐ 서버가 FavoriteOnly를 지원하지 않는 경우 클라이언트 필터링
                if (_showOnlySentFavorite)
                    notes = notes.Where(n => n.IsSenderFavorite).ToList();

                _sentNotes.Clear();
                foreach (var n in notes)
                    _sentNotes.Add(n);
            }
            catch (Exception ex)
            {
                await this.ShowAppMessageAsync("예외 발생", ex.Message, "error");
            }
        }

        private async void BtnSentSearch_Click(object sender, RoutedEventArgs e)
        {
            await SearchSentNotesAsync();
        }

        private async void BtnSentFavoriteFilter_Click(object sender, RoutedEventArgs e)
        {
            _showOnlySentFavorite = !_showOnlySentFavorite;

            // UI 토글
            TxtSentFavoriteFilter.Text = _showOnlySentFavorite ? "★" : "☆";
            TxtSentFavoriteFilter.Foreground = _showOnlySentFavorite ? Brushes.Gold : Brushes.Gray;

            // 현재 조건 유지한 채 다시 검색
            await SearchSentNotesAsync();
        }


        private string _lastStatus = "";

        public void UpdateServerStatus(string log)
        {
            Dispatcher.Invoke(() =>
            {
                Color targetColor = Colors.Gray;
                string statusText = _lastStatus; // 기존 상태 기본값

                if (log.Contains("Connected") || log.Contains("Reconnected"))
                {
                    targetColor = Colors.LimeGreen;
                    statusText = "서버연결";
                }
                else if (log.Contains("Reconnecting"))
                {
                    targetColor = Colors.Gold;
                    statusText = "서버연결중...";
                }
                else if (log.Contains("closed", StringComparison.OrdinalIgnoreCase) ||
                         log.Contains("failed", StringComparison.OrdinalIgnoreCase) ||
                         log.Contains("Disconnected", StringComparison.OrdinalIgnoreCase))
                {
                    targetColor = Colors.Red;
                    statusText = "서버연결안됨";
                }
                else if (log.Contains("EndSession", StringComparison.OrdinalIgnoreCase) ||
                         log.Contains("StreamFrames finished", StringComparison.OrdinalIgnoreCase))
                {
                    // 세션 종료는 서버연결과 무관 → 상태 유지
                    return;
                }
                else
                {
                    // ✅ 기타 로그는 무시 (초기화 안 함)
                    return;
                }

                _lastStatus = statusText;
                AnimateStatusColor(targetColor);
                TxtServerStatus.Text = statusText;
            });
        }

        // ⚙️ 설정 버튼 클릭
        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            //// 설정 창 열기
            //var settingsWin = new SettingsWindow
            //{
            //    Owner = this
            //};
            //settingsWin.ShowDialog();
        }

        // 📁 파일 보기 버튼 클릭
        private void BtnFiles_Click(object sender, RoutedEventArgs e)
        {
            // 파일 탐색기 열기
            try
            {  
                string docPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string receivePath = Path.Combine(docPath, "receiveFile");
                Directory.CreateDirectory(receivePath);

                Process.Start("explorer.exe", receivePath);
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("파일 열기 오류", ex.Message, "error");
            }
        }

        // 💌 쪽지함 버튼 클릭
        private void BtnNotes_Click(object sender, RoutedEventArgs e)
        {
            // 우측 쪽지 탭 포커스 (NoteTabControl이 존재할 경우)
            NoteTabControl.SelectedIndex = 0;
            Util.Flash(this, count: 2);
        }

        // 🚪 로그아웃 버튼 클릭
        private async void BtnLogout_Click(object sender, RoutedEventArgs e)
        {   
            // ✅ 수락/거절 여부 확인 (MahApps Dialog)
            var confirmed = await AppDialog.Show("로그아웃 하시겠습니까?", "question", confirm: true) == true;

            if (confirmed)
            {
                // 현재 SignalR 연결 종료
                var connection = SignalRService.Instance.Connection;
                if (connection != null && connection.State == HubConnectionState.Connected)
                    await connection.StopAsync();

                // 로그인 창 다시 표시
                var loginWin = new LoginWindow();
                loginWin.Show();

                this.Close();
            }
        }

        private void BtnViewPage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string url = "https://www.cefc.kr/index2.jsp";
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true // ✅ 반드시 true로 해야 기본 브라우저에서 실행됨
                });
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("오류", $"페이지 열기 실패: {ex.Message}", "error");
            }
        }

        //
        // ⭐ 중요표시(즐겨찾기) 토글 클릭
        //
        private async void ToggleFavorite_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 🔹 클릭한 버튼에서 NoteDto 가져오기
                var btn = sender as System.Windows.Controls.Button;
                var note = btn?.DataContext as NoteDto; // ✅ Tag 대신 DataContext 사용
                if (note == null) return;

                // 1️. UI 즉시 토글 (바로 별 바뀌게)
                note.IsFavorite = !note.IsFavorite;

                // 2️. 서버 요청 페이로드 구성
                var payload = new
                {
                    noteId = note.Note_Id,
                    receiverId = Global.CurrentUserId,
                    favorite = note.IsFavorite
                };

                // 3️. 서버에 POST (DB 반영)
                var res = await HttpClientHelper.PostAsync("api/note/favorite", payload);
                if (!res.IsSuccessStatusCode)
                {
                    // 실패 시 롤백
                    note.IsFavorite = !note.IsFavorite;
                    await AppDialog.Show("⚠️ 중요표시 저장 실패", "error");
                }
            }
            catch (Exception ex)
            {
                await AppDialog.Show($"서버 오류: {ex.Message}", "error");
            }
        }

        private async void ToggleSentFavorite_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 클릭한 버튼의 DataContext = NoteDto
                var btn = sender as System.Windows.Controls.Button;
                var note = btn?.DataContext as NoteDto;
                if (note == null)
                    return;

                // 1️. UI 즉시 토글
                note.IsSenderFavorite = !note.IsSenderFavorite;

                // 2️. 서버 요청 (보낸 쪽지는 수신자 대표가 없으므로 SENDER_ID 기반)
                var payload = new
                {
                    noteId = note.Note_Id,
                    receiverId = "",
                    favorite = note.IsSenderFavorite
                };

                var res = await HttpClientHelper.PostAsync("api/note/sent/favorite", payload);
                if (!res.IsSuccessStatusCode)
                {
                    note.IsFavorite = !note.IsFavorite; // 롤백
                    await AppDialog.Show("⚠️ 중요표시 저장 실패", "error");
                }
            }
            catch (Exception ex)
            {
                await AppDialog.Show($"서버 오류: {ex.Message}", "error");
            }
        }

        /// <summary>
        /// 🎨 상태 색상 부드럽게 전환 (ColorAnimation)
        /// </summary>
        private void AnimateStatusColor(Color targetColor)
        {
            var animation = new ColorAnimation
            {
                To = targetColor,
                Duration = TimeSpan.FromMilliseconds(400),
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
            };

            _statusBrush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
        }
    }
}
