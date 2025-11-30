/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : ChatHub.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - SignalR 기반 실시간 채팅 허브 (ChatHub)
 *  - 주요 기능:
 *      ① 사용자 연결 및 연결 해제 관리 (OnConnected / OnDisconnected)
 *      ② 실시간 메시지 송수신 (채팅, 알림, 공지사항)
 *      ③ 채팅방 참여 및 나가기 처리
 *      ④ 쪽지 및 공지사항 실시간 전파
 *      ⑤ 읽음 처리 / 사용자 변경 알림
 * 
 * Dependencies :
 *  - ChatService     : 메시지 저장 및 읽음 처리
 *  - UserService     : 사용자 연결 정보 및 상태 관리
 *  - NoteService     : 쪽지 전송 및 조회
 *  - NoticeService   : 공지사항 전파 및 조회
 *  - ConnectionMapping : SignalR 연결ID ↔ 사용자 매핑 관리
 * 
 * Authorization :
 *  - SignalR 연결 시 userId를 QueryString으로 전달받아 인증 처리
 *****************************************************************************************/

using KyoboChat.Shared.Dtos;
using KyoboChatServer.Models;
using KyoboChatServer.Services;
using Microsoft.AspNetCore.SignalR;

namespace KyoboChatServer.Hubs
{
    public class ChatHub : Hub
    {
        private readonly ChatService _chatService;
        private readonly UserService _userService;
        private readonly NoteService _noteService;
        private readonly NoticeService _noticeService;
        private readonly ConnectionMapping _mapping;
        // ✅ 생성자 (DI)
        public ChatHub(ChatService chatService,
                       UserService userService,
                       NoteService noteService,
                       NoticeService noticeService,
                       ConnectionMapping mapping)
        {
            _chatService = chatService;
            _noteService = noteService;
            _userService = userService;
            _noticeService = noticeService;
            _mapping = mapping;
        }

        /**********************************************
         * 🔗 사용자 연결 이벤트
         * - SignalR 클라이언트가 허브에 연결될 때 호출
         * - ConnectionId와 IP, UserId를 매핑 관리
         * - 전체 클라이언트에 "UserStatusChanged" 알림 전송
         **********************************************/
        //public override async Task OnConnectedAsync()
        //{
        //    var httpContext = Context.GetHttpContext();
        //    var userId = httpContext?.Request.Query["userId"].ToString() ?? "Unknown";
        //    var ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString();

        //    _mapping.Add(Context.ConnectionId, userId, ipAddress);
        //    Console.WriteLine($"[Connected] {userId} ({Context.ConnectionId}) IP:{ipAddress}");

        //    await base.OnConnectedAsync();

        //    if (!string.IsNullOrEmpty(userId))
        //        await Clients.All.SendAsync("UserStatusChanged", userId, true, ipAddress);
        //}

        public override async Task OnConnectedAsync()
        {
            var httpContext = Context.GetHttpContext();
            var userId = httpContext?.Request.Query["userId"].ToString() ?? "Unknown";
            var ipAddress = httpContext?.Connection.RemoteIpAddress?.ToString();

            // ✅ 1️⃣ 중복 연결 제거 (같은 사용자 기존 ConnectionId 제거)
            var existingConnections = _mapping.GetConnectionsByUser(userId);
            if (existingConnections.Any())
            {
                foreach (var oldConn in existingConnections)
                {
                    _mapping.Remove(oldConn);
                    Console.WriteLine($"[Reconnect] 기존 연결 제거: {userId} ({oldConn})");
                }
            }

            // ✅ 2️⃣ 신규 연결 등록
            _mapping.Add(Context.ConnectionId, userId, ipAddress);
            Console.WriteLine($"[Connected] {userId} ({Context.ConnectionId}) IP:{ipAddress}");

            await base.OnConnectedAsync();

            // ✅ 3️⃣ 접속 상태 알림
            if (!string.IsNullOrEmpty(userId))
                await Clients.All.SendAsync("UserStatusChanged", userId, true, ipAddress);
        }


        /**********************************************
         * 🔌 사용자 연결 해제 이벤트
         * - ConnectionMapping에서 연결 제거
         * - 전체 클라이언트에 접속 종료 알림
         **********************************************/
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            var userId = _mapping.GetUserId(Context.ConnectionId);
            _mapping.Remove(Context.ConnectionId);

            Console.WriteLine($"[Disconnected] {Context.ConnectionId}");

            if (!string.IsNullOrEmpty(userId))
                await Clients.All.SendAsync("UserStatusChanged", userId, false, "");

            await base.OnDisconnectedAsync(exception);
        }

        /**********************************************
         * 👥 현재 접속자 목록 반환
         * - 연결된 사용자 ID 리스트 반환
         **********************************************/
        public Task<List<string>> GetOnlineUsers()
        {
            var users = _mapping.GetAll().Values
                .Select(c => c.UserId)
                .Distinct()
                .ToList();

            return Task.FromResult(users);
        }

        /**********************************************
         * 🏠 채팅방 참여
         * - 지정된 roomId 그룹에 ConnectionId 추가
         * - 최근 메시지를 로드하여 호출자에게만 전송
         **********************************************/
        public async Task JoinRoom(string roomId, string userId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, roomId);

            var recentMessages = await _chatService.GetMessagesAsync(roomId, userId);
            await Clients.Caller.SendAsync("LoadMessages", recentMessages);
        }

        /**********************************************
         * 💬 메시지 전송
         * - 메시지 DB 저장 후 해당 채팅방 그룹에 브로드캐스트
         **********************************************/
        public async Task SendChatMessage(ChatMessageDto msg)
        {
            try
            {
                //var saved = await _chatService.SaveMessageAsync(msg.RoomId, msg.SenderId, msg.Content);
                var saved = await _chatService.SaveMessageAsync(msg);
                saved.Sender_Nm = msg.SenderNm ?? msg.SenderId;

                await Clients.Group(msg.RoomId).SendAsync("ReceiveMessage", saved);
                Console.WriteLine($"[RoomUpdated] broadcast for room {msg.RoomId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] SendChatMessage failed: {ex.Message}");
                await Clients.Caller.SendAsync("Error", "메시지 저장 중 오류가 발생했습니다.");
            }
        }

        /**********************************************
         * 🆕 채팅방 생성 후 참여자에게 알림
         * - receiverIds 사용자들에게 RoomUpdated 이벤트 전송
         **********************************************/
        public async Task MakeChatRoom(string roomId, List<string> receiverIds)
        {
            var connections = await _userService.GetUserConnectionsAsync(receiverIds);

            foreach (var connId in connections)
                await Clients.Client(connId).SendAsync("RoomUpdated", roomId);
        }

        /**********************************************
         * ✅ 메시지 읽음 처리
         * - 메시지를 읽은 사용자를 DB에 반영
         * - 동일 방 내 모든 클라이언트에 읽음 정보 브로드캐스트
         **********************************************/
        public async Task MarkAsRead(long messageId, string roomId, string userId)
        {
            try
            {
                await _chatService.MarkMessageReadAsync(messageId, userId);

                await Clients.Group(roomId).SendAsync("MessageRead", new
                {
                    MessageId = messageId,
                    UserId = userId,
                    ReadAt = DateTime.Now
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] MarkAsRead failed: {ex.Message}");
            }
        }

        /**********************************************
         * 🚪 채팅방 나가기
         * - DB에서 참가자 삭제, 남은 인원이 없으면 방 삭제
         * - 나간 사용자의 시스템 메시지 저장 후 브로드캐스트
         **********************************************/
        public async Task DeleteRoom(string roomId, string userId, string userName)
        {
            try
            {
                await _chatService.LeaveRoomAsync(roomId, userId, userName);
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId);

                ChatMessageDto msg = new ChatMessageDto();
                msg.IsImage = false;
                msg.RoomId = roomId;
                msg.SenderId = userId;

                var saved = await _chatService.SaveMessageAsync(msg, $"{userName}님이 나가셨습니다.");
                await Clients.Group(roomId).SendAsync("RoomUpdated", roomId);

                Console.WriteLine($"[DeleteRoom] {userName} left room {roomId}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] DeleteRoom failed: {ex.Message}");
                await Clients.Caller.SendAsync("Error", "방 나가기/삭제 중 오류가 발생했습니다.");
            }
        }

        /**********************************************
         * 📬 쪽지 전송 데이터 수신 처리
         * - 쪽지 내용 및 첨부파일 정보를 대상 사용자들에게 푸시
         **********************************************/
        public async Task ReceiveNotsDataAsync(long note_id, List<string> receiverIds)
        {
            try
            {
                var (note, files) = await _noteService.GetNoteWithFilesAsync(note_id, "send", "");
                var connections = await _userService.GetUserConnectionsAsync(receiverIds);

                foreach (var connId in connections)
                    await Clients.Client(connId).SendAsync("ReceiveNotsData", note);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Hub Error] ReceiveNotsDataAsync: {ex.Message}\n{ex.StackTrace}");
                throw;
            }
        }

        /**********************************************
         * 📢 공지사항 실시간 전파
         * - 모든 연결된 사용자에게 공지사항 전달
         **********************************************/
        public async Task ReceiveNoticeDataAsync(string notice_id)
        {
            try
            {
                var notice = await _noticeService.SearchNoticeAsync(notice_id);
                await Clients.All.SendAsync("ReceiveNoticeData", notice);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Hub Error] ReceiveNoticeDataAsync: {ex.Message}\n{ex.StackTrace}");
                throw;
            }
        }

        /**********************************************
         * 🧩 사용자 정보 변경 브로드캐스트
         * - 사용자 이름/정보 변경 시 모든 클라이언트에 반영
         **********************************************/
        public async Task UserChangedAsync(string user_id, string user_name)
        {
            try
            {
                await Clients.All.SendAsync("UserChanged", user_id, user_name);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Hub Error] UserChangedAsync: {ex.Message}\n{ex.StackTrace}");
                throw;
            }
        }

        /**********************************************
             * 🖥️ RustDesk 원격지원 실행 명령
             * - 제어자가 호출하면 피제어자에게 실행 명령 전송
             * - (제어자 → Hub → 피제어자)
             **********************************************/
        public async Task RunRustDesk(string targetUserId, string pin)
        {
            try
            {
                             // 호출자(Helper) 식별
                var helperId = _mapping.GetUserId(Context.ConnectionId) ?? "Unknown";

                Console.WriteLine($"[RunRustDesk] helper={helperId} → target={targetUserId}, pin={pin}");
    
                          // 대상 사용자 연결 목록 조회
                var connections = _mapping.GetConnectionsByUser(targetUserId);
                if (connections == null || !connections.Any())
                {
                    Console.WriteLine($"[RunRustDesk] 대상 사용자({targetUserId})가 오프라인입니다.");
                    await Clients.Caller.SendAsync("RemoteSupportFailed", targetUserId, "상대방이 오프라인 상태입니다.");
                    return;
                }

                            // 피제어자에게 신호 전송
                foreach (var connId in connections)
                    await Clients.Client(connId).SendAsync("OnRunRustDesk", helperId, pin);

                            // 제어자에게 성공 알림
                await Clients.Caller.SendAsync("RemoteSupportRequested", targetUserId, pin);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Hub Error] RunRustDesk: {ex.Message}\n{ex.StackTrace}");
                await Clients.Caller.SendAsync("RemoteSupportFailed", targetUserId, ex.Message);
            }
        }
    }
}