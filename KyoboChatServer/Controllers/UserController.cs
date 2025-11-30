/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : UserController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 사용자(User) 관련 기능을 제공하는 컨트롤러
 *  - 주요 기능:
 *      ① 현재 접속중인 사용자 목록 조회
 *      ② SignalR 연결(등록/제거) 관리 (테스트/관리용)
 *      ③ 사용자 비밀번호 변경
 *      ④ 개별 사용자 상세 정보 조회
 * 
 * Dependencies :
 *  - UserService : 사용자 정보 관리 및 인증 관련 서비스
 *  - ConnectionDto, ChangePasswordDto : 사용자 연결 및 비밀번호 변경 요청 DTO
 * 
 * Authorization :
 *  - [Authorize] : JWT 인증 필요 (로그인된 사용자만 접근 가능)
 *****************************************************************************************/

using KyoboChatServer.Hubs;
using KyoboChatServer.Models;
using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // ✅ JWT 인증 필수
    public class UserController : ControllerBase
    {
        private readonly UserService _service; // ✅ 사용자 관련 서비스
        private readonly ConnectionMapping _mapping;         // 현재 접속 사용자 관리

        // ✅ 생성자 (DI)
        public UserController(ConnectionMapping mapping, UserService service)
        {
            _service = service;
            _mapping = mapping;
        }

        /**********************************************
         * 👥 현재 접속 중인 사용자 목록 조회
         * - SignalR 기반 연결 사용자 리스트 반환
         * 
         * 예시:
         *   GET /api/user/online
         **********************************************/
        [HttpGet("online")]
        public async Task<IActionResult> GetOnlineUsers()
        {
            var users = await _service.GetOnlineUsersAsync();
            return Ok(users);
        }

        /**********************************************
         * 🔗 사용자 연결 등록 (테스트/관리용)
         * - SignalR 연결 ID를 DB 또는 메모리 매핑에 등록
         * - 현재 접속자 수와 설정된 최대 인원 수(MaxUsers)를 비교
         * 
         * 예시:
         *   POST /api/user/connection
         *   Body:
         *   {
         *       "userId": "user01",
         *       "connectionId": "abcd-1234"
         *   }
         **********************************************/
        [HttpPost("connection")]
        public async Task<IActionResult> RegisterConnection([FromBody] ConnectionDto dto)
        {
            await _service.RegisterConnectionAsync(dto.UserId, dto.ConnectionId);

            var result = await _service.GetOnlineUsersAsync();
            var userCount = result.Count();

            // ✅ appsettings.json의 MaxUsers 값 불러오기
            var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            var _max_users = config["ChatSettings:MaxUsers"];            

            int maxUsers = int.TryParse(_max_users, out var parsed) ? parsed : 10;

            bool isAllowed = userCount < maxUsers;
            return Ok(isAllowed);
        }

        /**********************************************
         * ❌ 사용자 연결 제거 (테스트/관리용)
         * - 연결 ID를 기반으로 현재 접속자 목록에서 제거
         * 
         * 예시:
         *   DELETE /api/user/connection
         *   Body:
         *   {
         *       "userId": "user01",
         *       "connectionId": "abcd-1234"
         *   }
         **********************************************/
        [HttpDelete("connection")]
        public async Task<IActionResult> RemoveConnection([FromBody] ConnectionDto dto)
        {
            await _service.RemoveConnectionAsync(dto.UserId, dto.ConnectionId);
            return Ok();
        }

        /**********************************************
         * 🔑 비밀번호 변경
         * - 현재 비밀번호 검증 후 새로운 비밀번호로 갱신
         * 
         * 예시:
         *   POST /api/user/change-password
         *   Body:
         *   {
         *       "userId": "user01",
         *       "currentPassword": "1234",
         *       "newPassword": "abcd"
         *   }
         **********************************************/
        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
        {
            var result = await _service.ChangePasswordAsync(dto.UserId, dto.CurrentPassword, dto.NewPassword);

            if (!result)
                return BadRequest("비밀번호 변경 실패 (현재 비밀번호 불일치 또는 사용자 없음)");

            return Ok("비밀번호가 성공적으로 변경되었습니다.");
        }

        /**********************************************
         * 👤 개별 사용자 상세 정보 조회
         * - 사용자 ID 기준으로 상세 정보 반환
         * 
         * 예시:
         *   GET /api/user/getUserDetail/user01
         **********************************************/
        [HttpGet("getUserDetail/{userId}")]
        public async Task<IActionResult> GetUserDetail(string? userId)
        {
            var userdetail = await _service.GetUserDetailAsync(userId);

            if (userdetail == null)
                return BadRequest(new { message = "User not found" });

            return Ok(userdetail);
        }

        /**********************************************
        * 사용자 정보 수정
        **********************************************/
        [HttpPut("updateUser")]
        public async Task<IActionResult> UpdateUser([FromBody] User user)
        {
            var cnt = await _service.UpdateUserNotPasswordAsync(user);

            if (cnt != 0)
                return Ok(new { success = true });
            return NotFound(new { success = false, message = "해당 사용자를 수정하지 못했습니다." });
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
    }
}