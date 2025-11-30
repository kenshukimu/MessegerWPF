using KyoboChat.Shared.Dtos;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;

namespace KyoboChatServer.Data.Hubs
{
    public class RemoteHub : Hub
    {
        private static readonly ConcurrentDictionary<string, SessionInfo> _sessions = new();
        private static readonly ConcurrentDictionary<string, CancellationTokenSource> _activeStreams = new();

        private record SessionInfo
        {
            public string SessionId { get; init; } = string.Empty;
            public string? AgentId { get; set; }
            public string? HelperId { get; set; }
            public string? AgentConnId { get; set; }
            public string? HelperConnId { get; set; }
            public DateTime Created { get; init; } = DateTime.UtcNow;
            public long FrameCount { get; set; }
            public long BytesSent { get; set; }
            public DateTime LastFrame { get; set; } = DateTime.MinValue;
        }

        // ==============================================================
        // 🔹 1. Helper → Agent : 원격제어 요청
        // ==============================================================
        public async Task<string> RequestControl(StartSessionRequest req)
        {
            var sessionId = Guid.NewGuid().ToString("N");

            _sessions[sessionId] = new SessionInfo
            {
                SessionId = sessionId,
                HelperId = req.HelperId,
                HelperConnId = Context.ConnectionId,
                AgentId = req.AgentId
            };

            await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
            await Clients.Group(req.AgentId).SendAsync("OnConsentRequested", sessionId, req);

            Console.WriteLine($"📡 RequestControl: {req.HelperId} → {req.AgentId} (Session={sessionId})");
            return sessionId;
        }

        // ==============================================================
        // 🔹 2. Agent → Helper : 제어 요청 동의
        // ==============================================================
        public async Task ConsentReply(ConsentResult res)
        {
            if (!_sessions.TryGetValue(res.SessionId, out var info)) return;

            info.AgentConnId = Context.ConnectionId;
            await Groups.AddToGroupAsync(Context.ConnectionId, res.SessionId);

            await Clients.Group(res.HelperId).SendAsync("OnConsentResult", res);

            Console.WriteLine($"✅ ConsentReply: {res.AgentId} {(res.Accepted ? "ACCEPTED" : "DECLINED")} ({res.SessionId})");
        }

        // ==============================================================
        // 🔹 3. Agent → Helper : 프레임 스트리밍
        // ==============================================================
        public async Task StreamFrames(string sessionId, IAsyncEnumerable<SessionFrame> frames)
        {
            if (!_sessions.TryGetValue(sessionId, out var info))
                _sessions[sessionId] = info = new SessionInfo { SessionId = sessionId };

            if (_activeStreams.ContainsKey(sessionId))
            {
                Console.WriteLine($"⚠️ StreamFrames already active: {sessionId}");
                return;
            }

            Console.WriteLine($"🎞️ Stream started: {sessionId}");
            var cts = new CancellationTokenSource();
            _activeStreams[sessionId] = cts;

            try
            {
                await foreach (var f in frames.WithCancellation(cts.Token))
                {
                    info.FrameCount++;
                    info.BytesSent += f.Payload?.Length ?? 0;
                    info.LastFrame = DateTime.UtcNow;

                    await Clients.Group(sessionId).SendAsync("OnFrame", f);

                    // 5초마다 진단 로그
                    if (info.FrameCount % 150 == 0)
                    {
                        Console.WriteLine($"🎬 {sessionId}: {info.FrameCount} frames ({info.BytesSent / 1024 / 1024.0:F2}MB)");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine($"⏹️ Stream canceled ({sessionId})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Stream error ({sessionId}): {ex.Message}");
                await Clients.Group(sessionId).SendAsync("OnStreamError", sessionId, ex.Message);
            }
            finally
            {
                _activeStreams.TryRemove(sessionId, out _);
                Console.WriteLine($"🛑 Stream ended ({sessionId}) | Frames={info.FrameCount}, {info.BytesSent / 1024 / 1024.0:F2}MB");
            }
        }

        // ==============================================================
        // 🔹 4. 입력 이벤트 전달 (Helper → Agent)
        // ==============================================================
        public Task SendInput(InputEvent ev)
        {
            if (string.IsNullOrEmpty(ev.AgentId))
                return Task.CompletedTask;

            Console.WriteLine($"🖱️ InputEvent ({ev.Type}) to {ev.AgentId}");
            return Clients.Group(ev.AgentId).SendAsync("OnInput", ev);
        }

        // ==============================================================
        // 🔹 5. 세션 종료
        // ==============================================================
        public async Task EndSession(string sessionId)
        {
            try
            {
                if (_activeStreams.TryRemove(sessionId, out var cts))
                    cts.Cancel();

                await Clients.Group(sessionId).SendAsync("OnSessionClosed", sessionId);

                if (_sessions.TryRemove(sessionId, out var info))
                {
                    Console.WriteLine($"✅ Session closed ({sessionId}) — Frames={info.FrameCount}, {(info.BytesSent / 1024 / 1024.0):F2}MB");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ EndSession error ({sessionId}): {ex.Message}");
            }
        }

        // ==============================================================
        // 🔹 6. 연결 상태 관리
        // ==============================================================
        public override async Task OnConnectedAsync()
        {
            var http = Context.GetHttpContext();
            var userId = http?.Request.Query["userId"].ToString();
            var role = http?.Request.Query["role"].ToString();

            if (!string.IsNullOrEmpty(userId))
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, userId);
                Console.WriteLine($"✅ Connected: {userId} (Role={role})");
            }

            await base.OnConnectedAsync();
        }

        public override async Task OnDisconnectedAsync(Exception? ex)
        {
            Console.WriteLine($"❌ Disconnected: {Context.ConnectionId}, {ex?.Message}");

            // 연결 끊긴 Agent 또는 Helper의 세션 자동 종료
            var affected = _sessions
                .Where(kv => kv.Value.AgentConnId == Context.ConnectionId ||
                             kv.Value.HelperConnId == Context.ConnectionId)
                .Select(kv => kv.Key)
                .ToList();

            foreach (var sid in affected)
                await EndSession(sid);

            await base.OnDisconnectedAsync(ex);
        }

        // ==============================================================
        // 🔹 7. 모니터링
        // ==============================================================
        public IEnumerable<object> GetActiveSessions()
        {
            return _sessions.Values.Select(s => new
            {
                s.SessionId,
                s.AgentId,
                s.HelperId,
                Frames = s.FrameCount,
                MB = $"{s.BytesSent / 1024 / 1024.0:F2}",
                Status = (DateTime.UtcNow - s.LastFrame).TotalSeconds < 3 ? "Active" : "Idle",
                Uptime = $"{(DateTime.UtcNow - s.Created).TotalSeconds:F1}s"
            });
        }

        // ==============================================================
        // 🔹 8. WebRTC 시그널링 (SDP, ICE)
        // ==============================================================
        public async Task SendOffer(string targetUserId, string sdp)
        {
            await Clients.Group(targetUserId).SendAsync("OnOffer", Context.ConnectionId, sdp);
            Console.WriteLine($"📡 Offer → {targetUserId}");
        }

        public async Task SendAnswer(string targetUserId, string sdp)
        {
            await Clients.Group(targetUserId).SendAsync("OnAnswer", Context.ConnectionId, sdp);
            Console.WriteLine($"📡 Answer → {targetUserId}");
        }

        public async Task SendCandidate(string targetUserId, string candidate)
        {
            await Clients.Group(targetUserId).SendAsync("OnCandidate", Context.ConnectionId, candidate);
        }
    }
}
