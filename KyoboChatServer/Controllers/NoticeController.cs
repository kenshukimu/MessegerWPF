/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : NoticeController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 사내 공지사항(Notice) 관련 기능을 제공하는 컨트롤러
 *  - 주요 기능:
 *      ① 공지사항 등록
 *      ② 공지사항 목록 조회 (페이지네이션 지원)
 * 
 * Dependencies :
 *  - NoticeService : 공지사항 데이터 저장 및 조회를 담당하는 서비스
 *  - Notice : 공지사항 모델 (Title, Content, Created_By 등 포함)
 * 
 * Authorization :
 *  - 기본적으로 모든 사용자 접근 가능 (별도 [Authorize] 미적용)
 *  - 관리자 페이지에서는 AdminController를 통해 Broadcast 처리 가능
 *****************************************************************************************/

using KyoboChatServer.Models;
using KyoboChatServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class NoticeController : ControllerBase
    {
        private readonly NoticeService _service; // ✅ 공지사항 서비스

        // ✅ 생성자 (DI)
        public NoticeController(NoticeService service)
        {
            _service = service;
        }

        /**********************************************
         * 📄 공지사항 목록 조회 (페이지네이션 지원)
         * - page, limit 파라미터를 이용한 페이징 처리
         * - 최신순 정렬은 서비스 내부에서 수행
         * 
         * 예시:
         *   GET /api/notice/list?page=0&limit=10
         **********************************************/
        [HttpGet("list")]
        public async Task<IActionResult> GetNotices([FromQuery] int page = 0, [FromQuery] int limit = 10)
        {
            var notices = await _service.GetNoticesAsync(page, limit);
            return Ok(notices);
        }

        /**********************************************
         * 📝 공지사항 등록
         * - 제목, 내용, 작성자 정보를 전달받아 DB에 저장
         * - 성공 시 “공지 등록 완료” 메시지 반환
         * 
         * 예시:
         *   POST /api/notice/create
         *   Body:
         *   {
         *       "title": "서버 점검 안내",
         *       "content": "10월 5일 02:00~04:00 서버 점검 예정",
         *       "created_By": "관리자"
         *   }
         **********************************************/
        [HttpPost("create")]
        public async Task<IActionResult> CreateNotice([FromBody] Notice request)
        {
            await _service.InsertNoticeAsync(request.Title, request.Content, request.Created_By);
            return Ok(new { message = "공지 등록 완료" });
        }
    }
}
