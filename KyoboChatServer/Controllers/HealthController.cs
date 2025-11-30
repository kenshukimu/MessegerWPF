/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : HealthController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 서버의 라이선스 상태 및 유효성 검사를 담당하는 헬스체크(Health Check) 컨트롤러
 *  - 주요 기능:
 *      ① LicenseValidator를 이용하여 현재 라이선스 유효성 검증
 *      ② 라이선스 유효 여부, 사유, 라이선스 정보(Payload) 반환
 * 
 * Dependencies :
 *  - LicenseValidator : 라이선스 검증 로직 포함 (Keys 폴더 내 license.txt / public_key.pem 사용)
 *  - LicensePayload : 검증 결과의 상세 정보 객체
 * 
 * Authorization :
 *  - 별도 인증 불필요 (서버 상태 점검용)
 *****************************************************************************************/

using KyoboChatServer.Helper; // ✅ LicensePayload, LicenseValidator 참조
using Microsoft.AspNetCore.Mvc;
using Oracle.DataAccess.Client;
using Oracle.ManagedDataAccess.Client;
using System.Text;


namespace KyoboChatServer.Controllers
{
    /**********************************************
     * License 응답 DTO
     * - 유효성 결과, 사유, Payload 정보 포함
     **********************************************/
    public class LicenseResponse
    {
        public bool IsValid { get; set; }           // 라이선스 유효 여부
        public string Reason { get; set; }          // 유효하지 않을 경우 사유
        public LicensePayload? Payload { get; set; } // 라이선스 세부 정보 (회사명, MaxUsers 등)
    }

    [ApiController]
    [Route("api/[controller]")]
    public class HealthController : ControllerBase
    {
        private readonly ILogger<HealthController> _logger;
        private readonly IConfiguration _config;

        public HealthController(ILogger<HealthController> logger, IConfiguration config)
        {
            _logger = logger;
            _config = config;           
        }

        /**********************************************
                 * 라이선스 상태 확인 API
                 * - LicenseValidator.Validate() 호출
                 * - 유효 여부 및 사유, Payload 정보 반환
                 * 
                 * 예시:
         *   GET /api/health/GetLicense
         **********************************************/
        [HttpGet("GetLicense")]
        public IActionResult GetLicense()
        {
            var result = LicenseValidator.Validate();

            return Ok(new
            {
                result.IsValid,
                result.Reason,
                result.Payload
            });
        }

        /**********************************************
                * ② Oracle DB 연결 테스트
                * - ConnectionStrings:OracleDb 사용
                * - NLS_LANG은 ManagedDataAccess.Core에서는 무시됨
        **********************************************/
        //[HttpGet("DbTest")]
        //public IActionResult DbTest()
        //{
        //    string connStr = _config.GetConnectionString("OracleDb") ?? "";
        //    if (string.IsNullOrWhiteSpace(connStr))
        //        return BadRequest(new { status = "FAIL", message = "OracleDb connection string not found." });

        //    try
        //    {
        //        using var conn = new OracleConnection(connStr);
        //        conn.Open();

        //                      // ✅ 간단한 쿼리로 연결 테스트
        //        using var cmd = new OracleCommand("SELECT USER_ID, USER_NAME FROM CHATDB.USERS WHERE ROWNUM <= 3", conn);
        //        using var reader = cmd.ExecuteReader();

        //        while (reader.Read())
        //        {
        //            Console.WriteLine($"USER_ID: {reader.GetString(0)}, USER_NAME: {reader.GetString(1)}");
        //        }

        //        return Ok(new
        //        {
        //            status = "OK",
        //            version = conn.ServerVersion
        //        });
        //    }
        //    catch (Exception ex)
        //    {
        //        //_logger.LogError(ex, "Oracle DB connection test failed.");
        //        return StatusCode(500, new
        //        {
        //            status = "FAIL",
        //            message = ex.Message
        //        });
        //    }
        //}
        [HttpGet("DbTest")]
        public IActionResult DbTest()
        {
            try
            {
                // ✅ 한글/EUC-KR 코드 페이지 등록
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

                string connStr = _config.GetConnectionString("OracleDb");
                if (string.IsNullOrWhiteSpace(connStr))
                    return BadRequest(new { status = "FAIL", message = "OracleDb connection string not found." });

                using var conn = new Oracle.ManagedDataAccess.Client.OracleConnection(connStr);
                conn.Open();

                // ✅ ASCII 기반 DB에서 한글 깨짐 방지 (EUC-KR → UTF-8 변환)
                string sql = @"
            SELECT 
                USER_ID, 
                USER_NAME 
            FROM CHATDB.USERS 
            WHERE ROWNUM <= 3";

                using var cmd = new Oracle.ManagedDataAccess.Client.OracleCommand(sql, conn);
                using var reader = cmd.ExecuteReader();

                var results = new List<object>();
                while (reader.Read())
                {
                    results.Add(new
                    {
                        USER_ID = reader.GetString(0),
                        USER_NAME = reader.GetString(1)
                    });
                    Console.WriteLine($"USER_ID: {reader.GetString(0)}, USER_NAME: {reader.GetString(1)}");
                }

                return Ok(new
                {
                    status = "OK",
                    version = conn.ServerVersion,
                    data = results
                });
            }
            catch (Exception ex)
            {
                // ✅ 예외를 로깅하고 500 반환
                _logger.LogError(ex, "Oracle DB connection test failed.");
                return StatusCode(500, new
                {
                    status = "FAIL",
                    message = ex.Message
                });
            }
        }

        /**********************************************
                * ③ 단순 서버 Alive 확인 (모니터링용)
         **********************************************/
        [HttpGet("Ping")]
        public IActionResult Ping()
        {
            return Ok(new
            {
                status = "OK",
                server_time = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss")
            });
        }
    }
}