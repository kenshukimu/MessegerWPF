/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : AdminController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 관리자(Admin) 기능을 담당하는 ASP.NET Core Web API 컨트롤러 클래스
 *  - 주요 기능:
 *      ① 현재 접속자 관리 (SignalR 기반)
 *      ② 사용자 CRUD (등록, 수정, 삭제, 조회)
 *      ③ 공지사항 등록 및 조회 (DB 연동 및 Broadcast)
 *      ④ 강제 로그아웃 기능 (SignalR 클라이언트 통신)
 * 
 * Dependencies :
 *  - ConnectionMapping : 현재 접속자(ConnectionId, UserId 등) 관리 클래스
 *  - ChatHub : SignalR 허브, 클라이언트 메시지 전송용
 *  - NoticeService : 공지사항 DB 관리 서비스
 *  - UserService : 사용자 정보 DB 관리 서비스
 *****************************************************************************************/

using KyoboChatServer.Hubs;
using KyoboChatServer.Models;
using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [AllowAnonymous] // 인증 없이 호출 가능 (관리자 페이지 등에서 호출)
    public class AdminController : ControllerBase
    {
        private readonly ConnectionMapping _mapping;         // 현재 접속 사용자 관리
        private readonly IHubContext<ChatHub> _chatHub;      // SignalR HubContext
        private readonly NoticeService _noticeService;       // 공지사항 관련 서비스
        private readonly UserService _userService;           // 사용자 관리 서비스

        // ✅ 생성자 : DI(의존성 주입)
        public AdminController(ConnectionMapping mapping,
                               IHubContext<ChatHub> chatHub,
                               NoticeService noticeService,
                               UserService userService)
        {
            _mapping = mapping;
            _chatHub = chatHub;
            _noticeService = noticeService;
            _userService = userService;
        }

        /**********************************************
         * 현재 접속 중인 사용자 목록 조회 (SignalR 기반)
         **********************************************/
        [HttpGet("activeUsers")]
        public IActionResult GetActiveUsers()
        {
            var users = _mapping.GetAll()
                .Select(x => new
                {
                    ConnectionId = x.Key,
                    x.Value.UserId,
                    x.Value.IpAddress
                });
            return Ok(users);
        }

        /**********************************************
         * 사용자 전체 목록 또는 특정 사용자 조회
         **********************************************/
        [HttpGet("getUsers")]
        public async Task<IActionResult> GetUsers([FromQuery] string? userid)
        {
            var users = await _userService.GetUsersAsync(userid);
            return Ok(users);
        }

        /**********************************************
         * 특정 사용자 강제 로그아웃
         * (SignalR 클라이언트로 ForceLogout 이벤트 전송)
         **********************************************/
        [HttpPost("forceLogout/{connectionId}")]
        public async Task<IActionResult> ForceLogout(string connectionId)
        {
            await _chatHub.Clients.Client(connectionId).SendAsync("ForceLogout");
            return Ok(new { message = $"User {connectionId} logged out" });
        }

        /**********************************************
         * 공지사항 등록 및 Broadcast
         **********************************************/
        [HttpPost("pushNotice")]
        public async Task<IActionResult> PushNotice([FromBody] NoticeDto dto)
        {
            // DB 저장
            var noticeId = await _noticeService.InsertNoticeAsync(dto.Title, dto.Content, "관리자");
            return Ok(noticeId);
        }

        /**********************************************
         * 공지사항 목록 조회 (페이징)
         **********************************************/
        [HttpGet("notices")]
        public async Task<IActionResult> GetNotices(int page = 0, int limit = 50)
        {
            var notices = await _noticeService.GetNoticesAsync(page, limit);
            return Ok(notices);
        }

        /**********************************************
         * 사용자 삭제
         **********************************************/
        [HttpDelete("delUsers/{userId}")]
        public async Task<IActionResult> DelUsers(string userId)
        {
            var cnt = await _userService.DelUsersAsync(userId);

            if (cnt != 0)
                return Ok(new { success = true });
            return NotFound(new { success = false, message = "해당 사용자가 존재하지 않습니다." });
        }

        /**********************************************
         * 사용자 등록
         **********************************************/
        [HttpPost("addUser")]
        public async Task<IActionResult> AddUser([FromBody] User user)
        {
            var cnt = await _userService.AddUserAsync(user);

            if (cnt != 0)
                return Ok(new { success = true });
            return NotFound(new { success = false, message = "해당 사용자를 등록하지 못했습니다." });
        }

        /**********************************************
         * 사용자 정보 수정
         **********************************************/
        [HttpPut("updateUser")]
        public async Task<IActionResult> UpdateUser([FromBody] User user)
        {
            var cnt = await _userService.UpdateUserAsync(user);

            if (cnt != 0)
                return Ok(new { success = true });
            return NotFound(new { success = false, message = "해당 사용자를 수정하지 못했습니다." });
        }
    }

    /**********************************************
     * 공지사항 DTO (데이터 전달용 객체)
     **********************************************/
    public class NoticeDto
    {
        public string Title { get; set; }       // 공지 제목
        public string Content { get; set; }     // 공지 내용
        public DateTime Created_At { get; set; } // 작성일자
    }
}
