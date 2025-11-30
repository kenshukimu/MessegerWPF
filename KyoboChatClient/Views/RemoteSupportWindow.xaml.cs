using KyoboChat.Shared.Dtos;
using KyoboChatClient.Class;
using Microsoft.AspNetCore.SignalR.Client;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KyoboChatClient.Views
{
    public partial class RemoteSupportWindow : Window
    {
        private readonly string _agentId;
        private readonly string _helperId;
        private readonly string _sessionId;
        private readonly string _pin;
        private readonly bool _isAgent;

        private readonly CancellationTokenSource _cts = new();
        private DxgiH264Encoder? _encoder;
        private DxgiH264Decoder? _decoder;
        private WriteableBitmap? _bitmap;

        private bool _controlMode = false;
        private bool _isClosing = false;
        private double _scaleX = 1, _scaleY = 1;
        private int _frameCount = 0;
        private DateTime _lastFrame = DateTime.Now;

        private Action<SessionFrame>? _onFrameHandler;

        public string SessionId => _sessionId;
        public bool IsAgent => _isAgent;

        public RemoteSupportWindow(string agentId, string helperId, string sessionId, string pin, bool isAgent)
        {
            InitializeComponent();

            _agentId = agentId;
            _helperId = helperId;
            _sessionId = sessionId;
            _pin = pin;
            _isAgent = isAgent;

            TxtPin.Text = _pin;
            TxtStatus.Text = "Connecting...";
            TxtStatus.Foreground = Brushes.Orange;

            Loaded += RemoteSupportWindow_Loaded;
            Closing += Window_Closing;
        }

        private async void RemoteSupportWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var conn = RemoteSignalRService.Instance.Connection;

            conn.Closed -= OnConnClosed;
            conn.Reconnecting -= OnConnReconnecting;
            conn.Reconnected -= OnConnReconnected;
            conn.Closed += OnConnClosed;
            conn.Reconnecting += OnConnReconnecting;
            conn.Reconnected += OnConnReconnected;

            UpdateStatus("Connected", Brushes.LightGreen);

            if (_isAgent)
                StartAgentMode();
            else
                StartHelperMode();
                InitWebRTCHandlers();
        }

        private Task OnConnClosed(Exception? ex) =>
            Dispatcher.InvokeAsync(() => UpdateStatus("Disconnected", Brushes.Red)).Task;

        private Task OnConnReconnecting(Exception? ex) =>
            Dispatcher.InvokeAsync(() => UpdateStatus("Reconnecting...", Brushes.Orange)).Task;

        private Task OnConnReconnected(string? id) =>
            Dispatcher.InvokeAsync(() => UpdateStatus("Connected", Brushes.LightGreen)).Task;

        #region ================= AGENT MODE =================
        private void StartAgentMode()
        {
            AppendLog("🎬 Agent 모드 시작 (화면 송신)");
            _encoder = new DxgiH264Encoder(1920, 1080);

            var channel = Channel.CreateBounded<SessionFrame>(
                new BoundedChannelOptions(5)
                {
                    SingleReader = true,
                    SingleWriter = true,
                    FullMode = BoundedChannelFullMode.DropOldest
                });

            // ✅ 프레임 전송 Task
            _ = Task.Run(async () =>
            {
                try
                {
                    await RemoteSignalRService.Instance.StreamFrames(_sessionId, channel.Reader.ReadAllAsync(), _cts.Token);
                }
                catch (Exception ex)
                {
                    AppendLog($"❌ StreamFrames 오류: {ex.Message}");
                }
            });

            // ✅ 캡처 및 인코딩 루프
            _ = Task.Run(async () =>
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        var frame = _encoder.EncodeNextFrame();
                        if (frame?.Length > 0)
                        {
                            await channel.Writer.WriteAsync(
                                new SessionFrame(frame, 0, 1920, 1080, true, _sessionId, _helperId, _pin),
                                _cts.Token);
                        }

                        await Task.Delay(33, _cts.Token); // 30fps
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    AppendLog($"❌ Encoder 오류: {ex.Message}");
                }
            });

            // ✅ 입력 이벤트 등록
            RemoteSignalRService.Instance.OnInput -= OnInputReceived;
            RemoteSignalRService.Instance.OnInput += OnInputReceived;
        }

        private void OnInputReceived(InputEvent input)
        {
            try
            {
                if (input.Type == "mouse")
                    InputSimulator.MoveAndClick(input.X, input.Y);
                else if (input.Type == "key")
                    InputSimulator.PressKey((System.Windows.Forms.Keys)input.Key);
            }
            catch (Exception ex)
            {
                AppendLog($"입력 주입 오류: {ex.Message}");
            }
        }
        #endregion

        #region ================= HELPER MODE =================
        private void StartHelperMode()
        {
            AppendLog("🧩 Helper 모드 시작 (화면 수신)");

            _decoder = new DxgiH264Decoder(1920, 1080);
            _bitmap = new WriteableBitmap(1920, 1080, 96, 96, PixelFormats.Bgra32, null);
            RemoteImage.Source = _bitmap;

            _onFrameHandler = frame =>
            {
                try
                {
                    if (_decoder == null || frame.Payload == null) return;
                    var bgra = _decoder.DecodeFrame(frame.Payload);
                    if (bgra.Length == 0) return;

                    Dispatcher.Invoke(() =>
                    {
                        var rect = new Int32Rect(0, 0, 1920, 1080);
                        _bitmap!.Lock();
                        _bitmap.WritePixels(rect, bgra, 1920 * 4, 0);
                        _bitmap.AddDirtyRect(rect);
                        _bitmap.Unlock();

                        _frameCount++;
                        if ((DateTime.Now - _lastFrame).TotalSeconds >= 1)
                        {
                            TxtFps.Text = $"{_frameCount} fps";
                            _frameCount = 0;
                            _lastFrame = DateTime.Now;
                        }

                        _scaleX = 1920 / Math.Max(1, RemoteImage.ActualWidth);
                        _scaleY = 1080 / Math.Max(1, RemoteImage.ActualHeight);
                    });
                }
                catch (Exception ex)
                {
                    AppendLog($"[Decode Error] {ex.Message}");
                }
            };

            RemoteSignalRService.Instance.OnFrame -= _onFrameHandler;
            RemoteSignalRService.Instance.OnFrame += _onFrameHandler;
        }
        #endregion

        private RTCPeerConnection? _pc;

        private void InitWebRTCHandlers()
        {
            var conn = RemoteSignalRService.Instance.Connection;

            conn.Remove("OnOffer");
            conn.On<string, string>("OnOffer", async (from, sdp) =>
            {
                AppendLog($"📩 Offer 수신 from {from}");

                // 1️⃣ PeerConnection 생성
                _pc = new RTCPeerConnection(new RTCConfiguration
                {
                    iceServers = new List<RTCIceServer> {
            new RTCIceServer { urls = "stun:stun.l.google.com:19302" }
        }
                });

                _pc.onconnectionstatechange += s => AppendLog($"🔗 Connection State: {s}");
                _pc.oniceconnectionstatechange += s => AppendLog($"❄️ ICE State: {s}");
                _pc.onicecandidate += async (ice) =>
                {
                    if (ice != null)
                        await conn.InvokeAsync("SendCandidate", _sessionId, ice.candidate);
                };

                // 2️⃣ SDP Offer 반영
                var remoteSdp = SDP.ParseSDPDescription(sdp);
                _pc.SetRemoteDescription(SIPSorcery.SIP.App.SdpType.offer, remoteSdp);

                // 3️⃣ Answer 생성
                var answer = _pc.createAnswer(null);
                _pc.setLocalDescription(answer);

                // 4️⃣ Answer 전송 (중요!)
                await conn.InvokeAsync("SendAnswer", _sessionId, answer.sdp);
                AppendLog("📡 Answer 전송 완료");
            });


            // 🔹 ICE Candidate 수신
            conn.Remove("OnCandidate");
            conn.On<string, string>("OnCandidate", (from, candidate) =>
            {
                _pc?.addIceCandidate(new RTCIceCandidateInit { candidate = candidate });
                AppendLog($"❄️ ICE Candidate 수신 from {from}");
            });
        }

        #region ================= 입력 송신 =================
        private async void RemoteImage_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!_controlMode || _isAgent) return;
            _isMousePressed = true;

            var pos = e.GetPosition(RemoteImage);
            var input = new InputEvent(_agentId, "mouse_down",
                (int)(pos.X * _scaleX), (int)(pos.Y * _scaleY),
                0, 0, true,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _sessionId);

            await RemoteSignalRService.Instance.SendInput(input);
        }

        private async void RemoteImage_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_controlMode || _isAgent || !_isMousePressed) return;

            var pos = e.GetPosition(RemoteImage);
            var input = new InputEvent(_agentId, "mouse_move",
                (int)(pos.X * _scaleX), (int)(pos.Y * _scaleY),
                0, 0, true,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _sessionId);

            await RemoteSignalRService.Instance.SendInput(input);
        }

        private async void RemoteImage_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!_controlMode || _isAgent) return;
            _isMousePressed = false;

            var pos = e.GetPosition(RemoteImage);
            var input = new InputEvent(_agentId, "mouse_up",
                (int)(pos.X * _scaleX), (int)(pos.Y * _scaleY),
                0, 0, false,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _sessionId);

            await RemoteSignalRService.Instance.SendInput(input);
        }

        private async void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (!_controlMode || _isAgent) return;
            var key = KeyInterop.VirtualKeyFromKey(e.Key);

            var input = new InputEvent(_agentId, "key", 0, 0, 0, key, true,
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), _sessionId);

            await RemoteSignalRService.Instance.SendInput(input);
        }
        #endregion

        #region ================= UI / 종료 처리 =================
        private void BtnControlMode_Checked(object sender, RoutedEventArgs e)
        {
            _controlMode = true;
            TxtControlState.Text = "제어 가능";
            TxtControlState.Foreground = Brushes.LightGreen;
            AppendLog("제어 모드 활성화");
        }

        private void BtnControlMode_Unchecked(object sender, RoutedEventArgs e)
        {
            _controlMode = false;
            TxtControlState.Text = "보기 전용";
            TxtControlState.Foreground = Brushes.LightGray;
            AppendLog("제어 모드 비활성화");
        }

        private async void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_isClosing) return;
            _isClosing = true;

            try
            {
                e.Cancel = true;
                AppendLog("🪟 창 닫기 감지 → 세션 정리 시작...");

                _cts.Cancel();

                if (_onFrameHandler != null)
                {
                    RemoteSignalRService.Instance.OnFrame -= _onFrameHandler;
                    _onFrameHandler = null;
                }

                RemoteSignalRService.Instance.OnInput -= OnInputReceived;
                _encoder?.Dispose();
                _decoder?.Dispose();

                var conn = RemoteSignalRService.Instance.Connection;
                if (conn.State == HubConnectionState.Connected)
                    await RemoteSignalRService.Instance.EndSession(_sessionId);

                if (conn.State != HubConnectionState.Disconnected)
                    await conn.StopAsync();

                AppendLog("✅ 세션 정리 완료 — 창 닫기 계속 진행");
            }
            catch (Exception ex)
            {
                AppendLog($"❌ 종료 중 오류: {ex.Message}");
            }
            finally
            {
                _isClosing = false;
                e.Cancel = false;
            }
        }
        #endregion

        #region ================= 유틸리티 =================
        private void AppendLog(string msg)
        {
            Dispatcher.Invoke(() =>
            {
                TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
                TxtLog.ScrollToEnd();
            }, DispatcherPriority.Background);
        }

        public void UpdateStatus(string text, Brush color)
        {
            TxtStatus.Text = text;
            TxtStatus.Foreground = color;
        }

        public void HandleRemoteInput(InputEvent input)
        {
            try
            {
                if (_isAgent)
                    return;

                double scaleX = _scaleX > 0 ? _scaleX : 1.0;
                double scaleY = _scaleY > 0 ? _scaleY : 1.0;

                switch (input.Type)
                {
                    case "mouse":
                    case "mouse_down":
                        AppendLog($"[입력] 마우스 클릭 ({input.X}, {input.Y})");
                        InputSimulator.MoveAndClick((int)(input.X / scaleX), (int)(input.Y / scaleY));
                        break;

                    case "mouse_move":
                        AppendLog($"[입력] 마우스 이동 ({input.X}, {input.Y})");
                        InputSimulator.MoveMouse((int)(input.X / scaleX), (int)(input.Y / scaleY));
                        break;

                    case "key":
                        AppendLog($"[입력] 키보드 {(input.Down ? "누름" : "뗌")}: {input.Key}");
                        var k = (System.Windows.Forms.Keys)input.Key;
                        if (input.Down)
                            InputSimulator.PressKeyDown(k);
                        else
                            InputSimulator.ReleaseKey(k);
                        break;
                }
            }
            catch (Exception ex)
            {
                AppendLog($"[입력 오류] {ex.Message}");
            }
        }

        private bool _isMousePressed = false;
        #endregion

        // ✅ 닫기 버튼 클릭 핸들러
        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AppendLog("🖱️ 닫기 버튼 클릭 → 창 닫기 요청");
                Close(); // 🔥 Window 닫기
            }
            catch (Exception ex)
            {
                AppendLog($"❌ BtnClose_Click 오류: {ex.Message}");
            }
        }
    }
}
