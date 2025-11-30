/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : CommonService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 공통 데이터 조회(Service Layer)
 *  - 시스템 전반에서 공용으로 사용하는 코드(Code) 및 부서(Department) 정보를 조회
 *  - 주요 기능:
 *      ① 공통 코드 조회 (CODES 테이블 기반)
 *      ② 부서(조직) 계층 구조 조회 (DEPARTMENTS 테이블 기반, 계층형 CONNECT BY 쿼리)
 * 
 * Database :
 *  - Table : CODES, DEPARTMENTS
 *  - Query :
 *      SELECT ... FROM CODES WHERE GROUP_ID = :GroupId
 *      SELECT ... FROM DEPARTMENTS CONNECT BY PRIOR ...
 * 
 * Dependencies :
 *  - OracleDapperContext : Oracle DB 연결 관리
 *  - Dapper              : ORM-like 쿼리 매핑
 *  - Models              : CodeDto, Department
 * 
 * Used by :
 *  - CommonController (GET /api/common/{groupId}, /api/common/getDepartmentList)
 *****************************************************************************************/

using Dapper;
using KyoboChatServer.Data;
using KyoboChatServer.Models;
using Oracle.ManagedDataAccess.Client;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// ✅ 공통 데이터 서비스 클래스
    /// - 코드 및 부서 데이터를 조회하는 기능 제공
    /// </summary>
    public class CommonService
    {
        private readonly OracleDapperContext _context; // DB 연결 컨텍스트

        // ✅ 생성자 (DI)
        public CommonService(OracleDapperContext context)
        {
            _context = context;
        }

        /* ===========================================================
         * 📋 공통 코드 조회
         * -----------------------------------------------------------
         * - GROUP_ID로 코드 목록을 조회
         * - 사용처: 사용자 상태, 직급, 부서 타입 등
         * =========================================================== */
        public async Task<IEnumerable<CodeDto>> GetCodesAsync(string groupId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            string sql = @"
                SELECT CODE_ID   AS CodeId,
                       CODE_NAME AS CodeName,
                       SORT_ORDER AS SortOrder,
                       IS_ACTIVE AS IsActive
                  FROM CODES
                 WHERE GROUP_ID = :GroupId
                   AND IS_ACTIVE = 'Y'
              ORDER BY SORT_ORDER, CODE_NAME";

            return await conn.QueryAsync<CodeDto>(sql, new { GroupId = groupId });
        }

        /* ===========================================================
         * 🏢 부서 목록 조회 (조직 트리 구조)
         * -----------------------------------------------------------
         * - 계층형 조직도를 “ > ” 구분자로 연결하여 표현
         * - Oracle의 CONNECT BY 문법 사용
         * - START WITH : 최상위 부서 (PARENT_DEPT IS NULL)
         * =========================================================== */
        public async Task<IEnumerable<Department>> GetDepartmentListAsync()
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            string sql = @"
                SELECT d.DEPT_ID AS Dept_Id,
                       LTRIM(SYS_CONNECT_BY_PATH(d.DEPT_NAME, ' > '), ' > ') AS Dept_Name
                  FROM DEPARTMENTS d
                 START WITH d.PARENT_DEPT IS NULL
            CONNECT BY PRIOR d.DEPT_ID = d.PARENT_DEPT
            ORDER SIBLINGS BY d.ORDER_NO";

            // 참고: 마지막 레벨(리프 노드)만 조회 시 => WHERE CONNECT_BY_ISLEAF = 1
            return await conn.QueryAsync<Department>(sql);
        }
    }
}