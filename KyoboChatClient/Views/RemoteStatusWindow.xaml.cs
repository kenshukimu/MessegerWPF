using KyoboChatClient.Class;
using Microsoft.AspNetCore.SignalR.Client;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;
using SIPSorceryMedia.FFmpeg;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace KyoboChatClient.Views
{
    public partial class RemoteStatusWindow : Window
    {
        private readonly string _sessionId;
        private readonly CancellationTokenSource _cts = new();
        private bool _isClosing = false;

        private RTCPeerConnection? _pc;
        private FFmpegVideoEndPoint? _ffmpegEndpoint;
        private ScreenCapturer? _capturer;

        private int _frameCount = 0;
        private long _totalBytes = 0;
        private DateTime _lastMeasure = DateTime.Now;

        public string SessionId => _sessionId;

        public RemoteStatusWindow(string sessionId)
        {
            InitializeComponent();
            _sessionId = sessionId;
            Loaded += Window_Loaded;
            Closing += Window_Closing;
        }

        private bool _started = false;

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (_started) return;  // ✅ 중복 방지
            _started = true;

            var screen = SystemParameters.WorkArea;
            Left = screen.Right - Width - 20;
            Top = screen.Bottom - Height - 20;

            AppendLog($"✅ Remote session started: {_sessionId}");
            await StartAgentModeAsync();
        }

        private async Task StartAgentModeAsync()
        {
            AppendLog("🎬 Agent 모드 시작 (FFmpeg 기반 H.264 인코딩)");

            _pc = new RTCPeerConnection(new RTCConfiguration
            {
                iceServers = new List<RTCIceServer> { new RTCIceServer { urls = "stun:stun.l.google.com:19302" } }
            });

            _pc.onconnectionstatechange += state => AppendLog($"🔗 Connection State: {state}");
            _pc.oniceconnectionstatechange += state => AppendLog($"❄️ ICE State: {state}");
            _pc.onicecandidate += async (ice) =>
            {
                if (ice != null)
                    await RemoteSignalRService.Instance.Connection
                        .InvokeAsync("SendCandidate", _sessionId, ice.candidate);
            };

            // ✅ H.264 포맷을 Reflection으로 안전하게 구성
            var h264Format = new SDPAudioVideoMediaFormat(SDPWellKnownMediaFormatsEnum.PCMU);

            var t = typeof(SDPAudioVideoMediaFormat);
            t.GetField("Codec", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(h264Format, "H264");
            t.GetField("m_codec", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(h264Format, "H264");
            t.GetField("ID", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(h264Format, 96);
            t.GetField("m_formatID", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(h264Format, 96);
            t.GetField("ClockRate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(h264Format, 90000);
            t.GetField("FormatParameters", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(h264Format, "packetization-mode=1;profile-level-id=42e01f");

            AppendLog("🎥 H.264 포맷 생성 완료 (Reflection 기반)");

            // ✅ 트랙 등록
            var videoTrack = new MediaStreamTrack(
                SDPMediaTypesEnum.video,
                false,
                new List<SDPAudioVideoMediaFormat> { h264Format });

            _pc.addTrack(videoTrack);

            /// SDP 이벤트
            var conn = RemoteSignalRService.Instance.Connection;
            conn.Remove("OnAnswer");
            conn.Remove("OnCandidate");

            conn.On<string, string>("OnAnswer", (from, sdp) =>
            {
                AppendLog($"📩 Answer 수신 from {from}");
                var remoteSdp = SDP.ParseSDPDescription(sdp);
                _pc.SetRemoteDescription(SIPSorcery.SIP.App.SdpType.answer, remoteSdp);
            });

            conn.On<string, string>("OnCandidate", (from, candidate) =>
            {
                _pc.addIceCandidate(new RTCIceCandidateInit { candidate = candidate });
            });

            // ✅ Offer 전송
            var offer = _pc.createOffer(null);
            _pc.setLocalDescription(offer);
            await conn.InvokeAsync("SendOffer", _sessionId, offer.sdp);
            AppendLog("📡 Offer 전송 완료");

            // ✅ 화면 캡처 + 인코딩 루프
            _ffmpegEndpoint = new FFmpegVideoEndPoint();
            _ffmpegEndpoint.RestrictFormats(f => f.Codec == VideoCodecsEnum.H264);
            AppendLog("🎥 FFmpegVideoEndPoint 생성 완료");

            _capturer = new ScreenCapturer(1920, 1080);

            // 내부 인코더 안정화 대기
            await Task.Delay(500);

            _ = Task.Run(async () =>
            {
                try
                {
                    while (!_cts.IsCancellationRequested)
                    {
                        if (_ffmpegEndpoint == null || _capturer == null)
                        {
                            await Task.Delay(50);
                            continue;
                        }

                        var raw = _capturer.CaptureFrame();
                        if (raw == null)
                        {
                            await Task.Delay(33);
                            continue;
                        }

                        _ffmpegEndpoint.ExternalVideoSourceRawSample(
                            0, 1920, 1080, raw, VideoPixelFormatsEnum.Bgra);

                        await Task.Delay(33);
                    }
                }
                catch (Exception ex)
                {
                    AppendLog($"❌ 인코딩 루프 오류: {ex.Message}");
                }
            });
        }

        private async void Window_Closing(object sender, CancelEventArgs e)
        {
            if (_isClosing) return;
            _isClosing = true;

            AppendLog("🪟 창 닫기 감지 → 세션 정리 시작...");
            _cts.Cancel(); // ✅ 루프 종료 먼저

            await Task.Delay(200); // 루프 종료 대기
            _capturer?.Dispose();
            _ffmpegEndpoint?.Dispose();
            _pc?.Close("ManualClose");

            AppendLog("✅ 자원 정리 완료 — 창 닫기 계속 진행");
        }

        private void AppendLog(string msg)
        {
            Dispatcher.Invoke(() =>
            {
                TxtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\n");
                TxtLog.ScrollToEnd();
            }, DispatcherPriority.Background);
        }

        private void BtnEnd_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AppendLog("🛑 [사용자 종료] 버튼 클릭 — 창 닫기 수행");
                Close(); // 현재 창 닫기
            }
            catch (Exception ex)
            {
                AppendLog($"❌ BtnEnd_Click 오류: {ex.Message}");
            }
        }

    }

    // ============================================================
    // ✅ 전체화면 캡처 (System.Drawing)
    // ============================================================
    public class ScreenCapturer : IDisposable
    {
        private readonly int _width;
        private readonly int _height;
        private readonly Bitmap _bitmap;
        private readonly Graphics _graphics;

        public ScreenCapturer(int width, int height)
        {
            _width = width;
            _height = height;
            _bitmap = new Bitmap(width, height);
            _graphics = Graphics.FromImage(_bitmap);
        }

        public byte[]? CaptureFrame()
        {
            try
            {
                _graphics.CopyFromScreen(0, 0, 0, 0, new System.Drawing.Size(_width, _height));
                using var ms = new MemoryStream();
                _bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Bmp);
                return ms.ToArray();
            }
            catch { return null; }
        }
        public void Dispose()
        {
            _graphics.Dispose();
            _bitmap.Dispose();
        }
    }
}
