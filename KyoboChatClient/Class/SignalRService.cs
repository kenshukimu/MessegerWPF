using KyoboChatClient.Helpers;
using KyoboChatClient.Models;
using Microsoft.AspNetCore.SignalR.Client;
using System.Windows;
using System.Windows.Threading;

namespace KyoboChatClient.Class
{
    /// <summary>
    /// ✅ SignalR 클라이언트 서비스 (Singleton)
    /// - 자동 재연결 / 이벤트 재등록 / JWT 토큰 유지 포함
    /// </summary>
    public class SignalRService
    {
        private static readonly Lazy<SignalRService> _instance = new(() => new SignalRService());
        public static SignalRService Instance => _instance.Value;

        public HubConnection? Connection { get; private set; }

        private string _userId = string.Empty;
        private string _token = string.Empty;
        private bool _isConnecting = false;
        private bool _isReconnecting = false;

        public event Action<string>? OnStatusLog;

        private readonly List<Action<HubConnection>> _eventRegistrations = new();


        private SignalRService() { }

        /// <summary>
        /// 🌐 서버 연결 시도 (중복 방지 + 메모리 누수 방지)
        /// </summary>
        public async Task ConnectAsync(string userId, string token)
        {
            if (_isConnecting || _isReconnecting)
            {
                Console.WriteLine("⚠️ 이미 SignalR 연결 시도 중 - ConnectAsync() 중복 호출 무시");
                return;
            }

            _isConnecting = true;

            _userId = userId;
            _token = token;

            // ✅ 기존 연결 정리
            await DisposeConnectionAsync();

            // ✅ 새 HubConnection 생성
            Connection = new HubConnectionBuilder()
                .WithUrl($"{Settings.Default.BaseUrl}chathub?userId={userId}", options =>
                {
                    options.AccessTokenProvider = () => Task.FromResult(token);
                })
                // 자동 재연결 대신 수동 제어
                .Build();

            RegisterConnectionEvents();

            try
            {
                await Connection.StartAsync();
                Console.WriteLine($"✅ SignalR 연결 성공 (User: {userId})");
                Log($"[SignalHub] Connected to {userId}");
                ReapplyEventHandlers();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ SignalR 연결 실패: {ex.Message}");
                Log($"[Connection closed]");
                //await RetryConnectLoop(); // 서버 꺼져 있으면 재시도 루프 진입
            }
            finally
            {
                _isConnecting = false;
            }
        }

        /// <summary>
        /// 🔁 재연결 루프 (서버 재기동 시 대기 / 메모리 안전)
        /// </summary>
        //private async Task RetryConnectLoop()
        //{
        //    if (_isReconnecting)
        //    {
        //        Console.WriteLine("⚠️ 이미 재연결 루프 실행 중 - 중복 방지");
        //        return;
        //    }

        //    _isReconnecting = true;
        //    int attempt = 0;

        //    while (true)
        //    {
        //        attempt++;
        //        try
        //        {
        //            Console.WriteLine($"🔄 서버 재연결 시도 중... (시도 {attempt})");
        //            await Task.Delay(5000);

        //            await ConnectAsync(_userId, _token);

        //            if (Connection != null && Connection.State == HubConnectionState.Connected)
        //            {
        //                Console.WriteLine("✅ 서버 재연결 성공!");
        //                break;
        //            }
        //        }
        //        catch (Exception ex)
        //        {
        //            Console.WriteLine($"⚠️ 재연결 실패: {ex.Message}");
        //        }
        //    }

        //    _isReconnecting = false;
        //}

        /// <summary>
        /// 🧹 기존 연결 Dispose + 메모리 정리
        /// </summary>
        public async Task DisposeConnectionAsync()
        {
            try
            {
                if (Connection != null)
                {
                    if (Connection.State != HubConnectionState.Disconnected)
                    {
                        await Connection.StopAsync();
                        Console.WriteLine("⚠️ 기존 SignalR 연결 중지 완료");
                        Log($"[Disconnected closed]");
                    }

                    await Connection.DisposeAsync();
                    Console.WriteLine("🧹 기존 SignalR 연결 Dispose 완료 (메모리 정리)");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Dispose 실패: {ex.Message}");
            }
            finally
            {
                Connection = null;
                GC.Collect(); // 장시간 연결 실패 시 강제 정리 (Debug용)
            }
        }

        /// <summary>
        /// 🔁 연결 이벤트 등록 (Closed, Reconnecting, Reconnected)
        /// </summary>
        private void RegisterConnectionEvents()
        {
            if (Connection == null) return;

            //Connection.Reconnecting += (error) =>
            //{
            //    Console.WriteLine("⚠️ 서버와의 연결 끊김. 재연결 중...");
            //    return Task.CompletedTask;
            //};

            //Connection.Reconnected += (connectionId) =>
            //{
            //    Console.WriteLine($"✅ 서버 재연결 완료 (ConnId={connectionId})");
            //    ReapplyEventHandlers(); // 새 연결 시 이벤트 다시 등록
            //    return Task.CompletedTask;
            //};

            // 3️⃣ 연결 완전히 종료됨
            // 클라이언트 SignalRService
            Connection.Closed += async (error) =>
            {
                Log($"Disconnected");                
                Console.WriteLine("❌ 서버 연결 종료 감지");
                await Task.Delay(3000); // 3초 대기
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        NotificationHelper.ShowToast("서버오류", "서버 종료로 인해서 어플리케이션을 종료합니다", "error");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Toast 실패: {ex.Message}");
                    }
                });

                await Task.Delay(1500); // 토스트 잠시 보여줌

                await DisposeConnectionAsync();
               
                // ✅ 항상 UI 스레드에서 실행되도록 보장
                await Application.Current.Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        Global.LogoutAndShowLoginWindow();
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("로그인창 표시 실패\n" + ex.Message,
                                        "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                });
            };
        }

        public async Task<List<string>> GetOnlineUsersAsync()
        {
            if (Connection == null || Connection.State != HubConnectionState.Connected)
                return new List<string>();

            try
            {
                // ✅ 서버의 GetOnlineUsers 메서드 호출
                var result = await Connection.InvokeAsync<List<string>>("GetOnlineUsers");
                return result ?? new List<string>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SignalR] 온라인 사용자 조회 실패: {ex.Message}");
                return new List<string>();
            }
        }

        /// <summary>
        /// 🔁 재연결 후 기존 이벤트 핸들러 재등록
        /// </summary>
        private void ReapplyEventHandlers()
        {
            if (Connection == null) return;
            foreach (var reg in _eventRegistrations)
            {
                reg.Invoke(Connection);
            }
        }

        // ===========================================================
              // 🔹 로그 출력
        // ===========================================================
        private void Log(string msg)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {msg}");
            if (msg.Contains("Connected") || msg.Contains("Closed") 
                || msg.Contains("Reconnecting")
                || msg.Contains("Disconnected"))
                OnStatusLog?.Invoke(msg);
        }

        #region 이벤트 핸들러 등록 메서드

        public void RegisterUserStatusHandler(Action<string, bool, string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("UserStatusChanged", handler));
            Connection?.On("UserStatusChanged", handler);
        }

        public void ChangeUserStatusHandler(Action<string, string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("UserChanged", handler));
            Connection?.On("UserChanged", handler);
        }

        public void RegisterRoomUpdatedHandler(Action<string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("RoomUpdated", handler));
            Connection?.On("RoomUpdated", handler);
        }

        public void RegisterSystemMessageHandler(Action<string, string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("SystemMessage", handler));
            Connection?.On("SystemMessage", handler);
        }

        public void NoteReceivedHandler(Action<NoteDto> handler)
        {
            _eventRegistrations.Add(conn => conn.On("ReceiveNotsData", handler));
            Connection?.On("ReceiveNotsData", handler);
        }

        public void NoticeReceivedHandler(Action<Notice> handler)
        {
            _eventRegistrations.Add(conn => conn.On("ReceiveNoticeData", handler));
            Connection?.On("ReceiveNoticeData", handler);
        }

        public void ForceDisconnectHandler(Action<string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("ForceDisconnect", handler));
            Connection?.On("ForceDisconnect", handler);
        }

        public void LoadMessagesHandler(Action<List<ChatMessage>> handler)
        {
            _eventRegistrations.Add(conn => conn.On("LoadMessages", handler));
            Connection?.On("LoadMessages", handler);
        }

        public void ReceiveMessageHandler(Action<ChatMessage> handler)
        {
            _eventRegistrations.Add(conn => conn.On("ReceiveMessage", handler));
            Connection?.On("ReceiveMessage", handler);
        }

        public void ServerShutdownHandler(Action<string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("ServerShutdown", handler));
            Connection?.On("ServerShutdown", handler);
        }

        public void OnRunRustDesknHandler(Action<string, string> handler)
        {
            _eventRegistrations.Add(conn => conn.On("OnRunRustDesk", handler));
            Connection?.On("OnRunRustDesk", handler);
        }


        #endregion
    }
}