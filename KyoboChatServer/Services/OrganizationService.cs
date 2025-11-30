/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : OrganizationService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 조직(Organization) 정보 조회를 담당하는 서비스 클래스
 *  - 주요 기능:
 *      ① 전체 조직(본부-팀-사용자) 목록을 Flat 형태로 반환
 *      ② Oracle Stored Procedure 기반 RefCursor 사용
 * 
 * Database :
 *  - Stored Procedure :
 *      • SP_GET_ORGANIZATION : 조직 정보(부서/팀/직원) 전체 반환
 * 
 * Characteristics :
 *  - Flat 구조로 반환되어 Controller/UI 계층에서 Tree 변환 처리 가능
 *  - 조직 계층 구조: HQ → Department → Team → User
 * 
 * Dependencies :
 *  - Oracle.ManagedDataAccess.Client : Oracle Provider
 *  - Dapper + Dapper.Oracle : Stored Procedure 매핑
 *  - IConfiguration : OracleDb 연결 문자열
 * 
 * Used by :
 *  - OrganizationController (GET /api/organization/flat)
 *****************************************************************************************/

using Dapper;
using Dapper.Oracle;
using Oracle.ManagedDataAccess.Client;
using System.Data;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// ✅ 조직도(Organization) 서비스
    /// - Stored Procedure를 통해 조직 계층 정보를 조회하여 Flat 형태로 반환
    /// </summary>
    public class OrganizationService
    {
        private readonly string _connectionString; // Oracle DB 연결 문자열

        // ✅ 생성자 (DI)
        public OrganizationService(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("OracleDb");
        }

        /**********************************************
         * 🏢 조직 목록 조회 (Flat 구조)
         * -----------------------------------------------------------
         * - Stored Procedure: SP_GET_ORGANIZATION
         * - 반환 형식: dynamic (컬럼: DEPT_ID, DEPT_NAME, PARENT_DEPT, USER_ID 등)
         * 
         * 예시:
         *   GET /api/organization/flat
         **********************************************/
        public async Task<IEnumerable<dynamic>> GetOrganizationFlatAsync()
        {
            using var conn = new OracleConnection(_connectionString);

            var p = new OracleDynamicParameters();
            p.Add("P_CURSOR", dbType: OracleMappingType.RefCursor, direction: ParameterDirection.Output);

            var result = await conn.QueryAsync<dynamic>(
                "SP_GET_ORGANIZATION",
                p,
                commandType: CommandType.StoredProcedure);

            return result;
        }
    }
}