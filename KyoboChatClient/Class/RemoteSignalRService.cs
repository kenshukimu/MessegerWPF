using KyoboChat.Shared.Dtos;
using Microsoft.AspNetCore.SignalR.Client;
using System.Collections.Concurrent;

namespace KyoboChatClient.Class
{
    public class RemoteSignalRService
    {
        private static RemoteSignalRService _instance;
        public static RemoteSignalRService Instance => _instance ??= new RemoteSignalRService();

        public HubConnection? Connection { get; private set; }

        public event Action<string, StartSessionRequest>? OnConsentRequested;
        public event Action<ConsentResult>? OnConsentResult;
        public event Action<SessionFrame>? OnFrame;
        public event Action<InputEvent>? OnInput;
        public event Action<string>? OnSessionClosed;
        public event Action<string>? OnStatusLog;

        private readonly ConcurrentDictionary<string, bool> _activeStreams = new();

        private bool _connecting = false;
        private string _baseUrl = string.Empty;
        private string _jwt = string.Empty;
        private string _userId = string.Empty;

        private readonly object _lock = new();

        // ===========================================================
        // 🔹 ConnectAsync
        // ===========================================================
        public async Task ConnectAsync(string baseUrl, string jwt, string userId)
        {
            if (_connecting) return;
            _connecting = true;

            _baseUrl = baseUrl;
            _jwt = jwt;
            _userId = userId;

            try
            {
                var hubUrl = $"{baseUrl.TrimEnd('/')}/remoteHub?userId={userId}";
                Log($"[RemoteHub] Connecting to {hubUrl}");

                Connection = new HubConnectionBuilder()
                    .WithUrl(hubUrl, opt => opt.AccessTokenProvider = () => Task.FromResult(jwt)!)
                    .WithAutomaticReconnect(new[]
                    {
                        TimeSpan.Zero,
                        TimeSpan.FromSeconds(2),
                        TimeSpan.FromSeconds(5),
                        TimeSpan.FromSeconds(10),
                        TimeSpan.FromSeconds(30)
                    })
                    .Build();

                RegisterConnectionEvents();
                RegisterServerHandlers();

                await Connection.StartAsync();
                Log("✅ RemoteHub Connected");
            }
            catch (Exception ex)
            {
                Log($"❌ Connection failed: {ex.Message}");
                _ = RetryConnectLoop();
            }
            finally
            {
                _connecting = false;
            }
        }

        // ===========================================================
        // 🔹 Connection 이벤트
        // ===========================================================
        private void RegisterConnectionEvents()
        {
            if (Connection == null) return;

            Connection.Reconnecting -= OnReconnecting;
            Connection.Reconnected -= OnReconnected;
            Connection.Closed -= OnClosed;

            Connection.Reconnecting += OnReconnecting;
            Connection.Reconnected += OnReconnected;
            Connection.Closed += OnClosed;
        }

        private Task OnReconnecting(Exception? ex)
        {
            Log($"🔄 Reconnecting... {ex?.Message}");
            return Task.CompletedTask;
        }

        private Task OnReconnected(string? id)
        {
            Log($"✅ Reconnected: {id}");
            RegisterServerHandlers();
            return Task.CompletedTask;
        }

        private async Task OnClosed(Exception? ex)
        {
            Log($"❌ Connection closed: {ex?.Message}");
            await RetryConnectLoop();
        }

        // ===========================================================
        // 🔹 서버 이벤트 핸들러 등록
        // ===========================================================
        private void RegisterServerHandlers()
        {
            if (Connection == null) return;

            lock (_lock)
            {
                // 중복 방지
                Connection.Remove("OnConsentRequested");
                Connection.Remove("OnConsentResult");
                Connection.Remove("OnSessionClosed");
                Connection.Remove("OnFrame");
                Connection.Remove("OnInput");
            }

            Connection.On<string, StartSessionRequest>("OnConsentRequested",
                (sid, req) => OnConsentRequested?.Invoke(sid, req));

            Connection.On<ConsentResult>("OnConsentResult",
                res => OnConsentResult?.Invoke(res));

            Connection.On<string>("OnSessionClosed",
                sessionId => OnSessionClosed?.Invoke(sessionId));

            Connection.On<SessionFrame>("OnFrame",
                frame => OnFrame?.Invoke(frame));

            Connection.On<InputEvent>("OnInput",
                input => OnInput?.Invoke(input));
        }

        // ===========================================================
        // 🔹 무한 재시도 루프
        // ===========================================================
        private async Task RetryConnectLoop()
        {
            while (true)
            {
                try
                {
                    Log("🔁 Trying to reconnect...");
                    await Task.Delay(5000);
                    await ConnectAsync(_baseUrl, _jwt, _userId);

                    if (Connection?.State == HubConnectionState.Connected)
                    {
                        Log("✅ RemoteHub reconnected successfully!");
                        break;
                    }
                }
                catch (Exception ex)
                {
                    Log($"⚠️ RetryConnectLoop error: {ex.Message}");
                }
            }
        }

        // ===========================================================
        // 🔹 로그 출력
        // ===========================================================
        private void Log(string msg)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {msg}");
            if (msg.Contains("Connected") || msg.Contains("Closed") || msg.Contains("Reconnecting"))
                OnStatusLog?.Invoke(msg);
        }

        // ===========================================================
        // 🔹 Hub 메서드들
        // ===========================================================
        public Task<string> RequestControl(StartSessionRequest req)
            => Connection!.InvokeAsync<string>("RequestControl", req);

        public Task SendConsent(ConsentResult result)
            => Connection!.InvokeAsync("ConsentReply", result);

        public async Task StreamFrames(string sessionId, IAsyncEnumerable<SessionFrame> frames, CancellationToken token)
        {
            if (Connection == null || Connection.State != HubConnectionState.Connected)
            {
                Log("⚠️ Connection not ready — reconnecting...");
                await RetryConnectLoop();
            }

            if (!_activeStreams.TryAdd(sessionId, true))
            {
                Log($"⚠️ Stream already active for {sessionId}");
                return;
            }

            try
            {
                Log($"🚀 StreamFrames started ({sessionId})");
                await Connection!.SendAsync("StreamFrames", sessionId, frames, token);
                Log($"🧹 StreamFrames finished ({sessionId})");
            }
            catch (OperationCanceledException)
            {
                Log($"⏹️ StreamFrames canceled ({sessionId})");
            }
            catch (Exception ex)
            {
                Log($"❌ StreamFrames error ({sessionId}): {ex.Message}");
            }
            finally
            {
                _activeStreams.TryRemove(sessionId, out _);
            }
        }

        public Task SendInput(InputEvent input)
            => Connection!.InvokeAsync("SendInput", input);

        public async Task EndSession(string sessionId)
        {
            if (Connection == null) return;
            try
            {
                if (Connection.State == HubConnectionState.Connected)
                {
                    await Connection.InvokeAsync("EndSession", sessionId);
                    Log($"✅ Session {sessionId} ended");
                }
                else
                {
                    Log($"⚠️ EndSession skipped — disconnected");
                }
            }
            catch (Exception ex)
            {
                Log($"❌ EndSession failed: {ex.Message}");
            }
        }

        // ===========================================================
        // 🔹 완전 초기화 / 재연결
        // ===========================================================
        public async Task ResetConnectionAsync(string baseUrl, string jwtToken, string userId)
        {
            if (_connecting) return;
            _connecting = true;

            try
            {
                Log("🔁 ResetConnectionAsync 시작");

                if (Connection != null)
                {
                    try { await Connection.StopAsync(); } catch { }
                    try { await Connection.DisposeAsync(); } catch { }
                }

                _baseUrl = baseUrl;
                _jwt = jwtToken;
                _userId = userId;

                var hubUrl = $"{baseUrl.TrimEnd('/')}/remoteHub?userId={userId}";
                Connection = new HubConnectionBuilder()
                    .WithUrl(hubUrl, opt => opt.AccessTokenProvider = () => Task.FromResult(jwtToken))
                    .WithAutomaticReconnect(new[]
                    {
                        TimeSpan.Zero,
                        TimeSpan.FromSeconds(2),
                        TimeSpan.FromSeconds(5),
                        TimeSpan.FromSeconds(10),
                        TimeSpan.FromSeconds(30)
                    })
                    .Build();

                RegisterConnectionEvents();
                RegisterServerHandlers();

                await Connection.StartAsync();
                Log("✅ ResetConnectionAsync 완료");
            }
            catch (Exception ex)
            {
                Log($"❌ ResetConnectionAsync 실패: {ex.Message}");
            }
            finally
            {
                _connecting = false;
            }
        }
    }
}
