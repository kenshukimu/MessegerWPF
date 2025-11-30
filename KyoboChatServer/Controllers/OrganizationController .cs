/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : OrganizationController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 조직(Organization) 관리 관련 API 컨트롤러
 *  - 주요 기능:
 *      ① 조직(본부-팀-사용자) 구조를 평면(Flat) 형태로 조회
 *      ② 향후 트리(Tree) 구조, 계층별 필터 등으로 확장 가능
 * 
 * Dependencies :
 *  - OrganizationService : 부서 및 사용자 조직도 정보 제공 서비스
 * 
 * Authorization :
 *  - [Authorize] : JWT 인증 필요 (로그인 사용자만 접근 가능)
 *****************************************************************************************/

using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // ✅ JWT 인증 필수
    public class OrganizationController : ControllerBase
    {
        private readonly OrganizationService _service; // ✅ 조직도 데이터 서비스

        // ✅ 생성자 (DI)
        public OrganizationController(OrganizationService service)
        {
            _service = service;
        }

        /**********************************************
         * 📋 조직도 전체 목록 (Flat 구조)
         * - 부서 및 사용자 정보를 계층 없이 평면화된 JSON으로 반환
         * - 클라이언트(UI)에서 트리 구조 구성 시 활용
         * 
         * 예시:
         *   GET /api/organization/flat
         **********************************************/
        [HttpGet("flat")]
        public async Task<IActionResult> GetFlat()
        {
            var flat = await _service.GetOrganizationFlatAsync();
            return Ok(flat); // ✅ JSON 그대로 반환
        }
    }
}