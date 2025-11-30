/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : OracleDapperContext.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - Oracle 데이터베이스 연결 관리를 위한 Dapper Context 클래스
 *  - 주요 기능:
 *      ① Oracle ConnectionString 로드 (appsettings.json)
 *      ② IDbConnection 객체 생성 및 반환
 *      ③ Dapper 기반 Repository/Service에서 재사용 가능
 * 
 * Dependencies :
 *  - Oracle.ManagedDataAccess.Client : Oracle DB Provider
 *  - Dapper : ORM-like lightweight SQL Mapper (확장용)
 *  - IConfiguration : 연결 문자열 관리 (DI 기반)
 * 
 * Used by :
 *  - 모든 Repository / Service 계층에서 DB 연결 생성 시 사용
 *****************************************************************************************/

using Oracle.ManagedDataAccess.Client;
using System.Data;

namespace KyoboChatServer.Data
{
    /// <summary>
    /// ✅ Oracle Dapper Context
    /// - Oracle DB 연결을 생성하여 Dapper 기반 쿼리 실행에 사용되는 클래스
    /// </summary>
    public class OracleDapperContext
    {
        private readonly string _connectionString; // Oracle DB 연결 문자열

        /// <summary>
        /// 생성자 : 구성 정보에서 Oracle 연결 문자열을 읽어 초기화
        /// </summary>
        /// <param name="config">IConfiguration (appsettings.json에서 DI)</param>
        public OracleDapperContext(IConfiguration config)
        {
            _connectionString = config.GetConnectionString("OracleDb");
        }

        /// <summary>
        /// Oracle DB 연결 객체를 생성하여 반환
        /// </summary>
        /// <returns>IDbConnection (OracleConnection)</returns>
        public IDbConnection CreateConnection()
            => new OracleConnection(_connectionString);
    }
}
