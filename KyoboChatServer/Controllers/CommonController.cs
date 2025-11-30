/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : CommonController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 공통 코드 및 조직(부서) 관련 데이터를 제공하는 API 컨트롤러
 *  - 주요 기능:
 *      ① 공통 코드 그룹 조회 (POSITION, USER_STATUS 등)
 *      ② 부서(Department) 목록 조회
 * 
 * Dependencies :
 *  - CommonService : 공통 코드 및 부서 정보 조회 서비스
 *  - Models : 코드 및 부서 관련 DTO 정의
 * 
 * Authorization :
 *  - 현재는 별도의 인증 제한 없음 ([Authorize] 미적용)
 *****************************************************************************************/

using KyoboChatServer.Services;
using Microsoft.AspNetCore.Mvc;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CommonController : ControllerBase
    {
        private readonly CommonService _service; // 공통 데이터 처리 서비스

        // ✅ 생성자 (DI)
        public CommonController(CommonService service)
        {
            _service = service;
        }

        /**********************************************
         * 특정 코드 그룹 조회
         * - 예: POSITION, USER_STATUS 등
         * - URL 예시: GET /api/common/POSITION
         **********************************************/
        [HttpGet("{groupId}")]
        public async Task<IActionResult> GetCodes(string groupId)
        {
            var codes = await _service.GetCodesAsync(groupId);
            return Ok(codes);
        }

        /**********************************************
         * 부서 목록 조회
         * - 전체 조직 트리 구성용
         * - URL 예시: GET /api/common/getDepartmentList
         **********************************************/
        [HttpGet("getDepartmentList")]
        public async Task<IActionResult> GetDepartmentList()
        {
            var departments = await _service.GetDepartmentListAsync();
            return Ok(departments);
        }
    }
}