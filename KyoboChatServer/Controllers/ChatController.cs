/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : ChatController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 채팅 관련 주요 기능을 제공하는 API 컨트롤러
 *  - 주요 기능:
 *      ① 채팅방 생성 및 조회
 *      ② 사용자별 채팅방 목록 조회
 *      ③ 메시지 전송 및 조회 (읽음 처리 포함)
 *      ④ 채팅방 참여자 관리
 * 
 * Dependencies :
 *  - ChatService : 채팅방 및 메시지 관리 (DB 연동)
 *  - ChatMessage, CreateRoomRequest : 데이터 모델
 * 
 * Authorization :
 *  - [Authorize] : JWT 인증을 통해 접근 제어
 *****************************************************************************************/

using KyoboChat.Shared.Dtos;
using KyoboChatServer.Data;
using KyoboChatServer.Models;
using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // ✅ JWT 인증 필요
    public class ChatController : ControllerBase
    {
        private readonly ChatService _service; // 채팅 비즈니스 로직 처리 서비스

        // ✅ 생성자 (DI)
        public ChatController(ChatService service)
        {
            _service = service;
        }

        /**********************************************
         * 채팅방 생성
         * - 요청된 사용자 목록으로 채팅방 생성
         * - 기존 동일 구성원이 존재할 경우 기존 방 재사용
         **********************************************/
        [HttpPost("room")]
        public async Task<IActionResult> CreateRoom([FromBody] CreateRoomRequest request)
        {
            string roomName = request.RoomName;
            List<string> userIds = ((IEnumerable<object>)request.UserIds)
                                    .Select(x => x.ToString())
                                    .ToList();

            var roomId = await _service.CreateOrGetChatRoomAsync(roomName, userIds);
            return Ok(new { roomId });
        }

        /**********************************************
         * 채팅방 검색
         * - RoomId 기준으로 특정 채팅방 조회
         **********************************************/
        [HttpGet("searchroom/{roomId}")]
        public async Task<IActionResult> SearchRoom(string roomId)
        {
            var rooms = await _service.SearchRoomAsync(roomId);
            return Ok(rooms);
        }

        /**********************************************
         * 사용자가 속한 채팅방 목록 조회
         **********************************************/
        [HttpGet("rooms/{userId}")]
        public async Task<IActionResult> GetUserRooms(string userId)
        {
            var rooms = await _service.GetUserRoomsAsync(userId);
            return Ok(rooms);
        }

        /**********************************************
         * 특정 채팅방의 참여자 목록 조회
         **********************************************/
        [HttpGet("participants/{roomId}")]
        public async Task<IActionResult> GetParticipants(string roomId)
        {
            var participants = await _service.GetRoomParticipantsAsync(roomId);
            return Ok(participants);
        }

        /**********************************************
         * 메시지 전송
         * - 메시지 저장 후 반환
         **********************************************/
        [HttpPost("message")]
        public async Task<IActionResult> SendMessage([FromBody] ChatMessageDto msg)
        {
            //ar saved = await _service.SaveMessageAsync(msg.Room_Id, msg.Sender_Id, msg.Message);
            var saved = await _service.SaveMessageAsync(msg);
            Console.WriteLine(saved);
            return Ok(saved);
        }

        /**********************************************
         * 메시지 조회
         * - 채팅방 ID와 사용자 ID 기반
         * - 읽음 여부 포함
         **********************************************/
        [HttpGet("messages/{roomId}")]
        public async Task<IActionResult> GetMessages(string roomId, [FromQuery] string userId)
        {
            var msgs = await _service.GetMessagesAsync(roomId, userId);
            return Ok(msgs);
        }

        /**********************************************
         * 메시지 읽음 처리
         * - 특정 메시지 ID와 사용자 ID를 기준으로 읽음 상태 업데이트
         **********************************************/
        [HttpPost("read")]
        public async Task<IActionResult> MarkAsRead([FromBody] dynamic request)
        {
            long messageId = request.MessageId;
            string userId = request.UserId;

            await _service.MarkMessageReadAsync(messageId, userId);
            return Ok(new { MessageId = messageId, UserId = userId });
        }

        /**********************************************
         * 메시지 조회 (페이징)
         * - 최신순 take개씩
         * - before(이전 메시지 기준시각) 파라미터 지원
         **********************************************/
        [HttpGet("messages/{roomId}/paged")]
        public async Task<IActionResult> GetMessagesPaged(
            string roomId,
            [FromQuery] string userId,
            [FromQuery] DateTime? before = null,
            [FromQuery] int take = 10)
        {
            var msgs = await _service.GetMessagesPagedAsync(roomId, userId, before, take);
            return Ok(msgs);
        }
    }
}