/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : NoticeService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 공지사항(Notice) 기능의 비즈니스 로직을 담당하는 서비스 클래스
 *  - 주요 기능:
 *      ① 공지사항 등록 (SP_INSERT_NOTICE 호출)
 *      ② 공지사항 목록 조회 (페이지네이션 적용)
 *      ③ 단일 공지사항 상세 조회
 * 
 * Database :
 *  - Table : NOTICES
 *  - Stored Procedure :
 *      • SP_INSERT_NOTICE : 신규 공지사항 등록 및 NOTICE_ID 반환
 * 
 * Dependencies :
 *  - Oracle.ManagedDataAccess.Client : ODP.NET Oracle Provider
 *  - Dapper : 쿼리 매핑
 *  - IConfiguration : ConnectionString (OracleDb)
 * 
 * Used by :
 *  - NoticeController (공지사항 등록/조회 API)
 *  - ChatHub (공지사항 실시간 전파)
 *****************************************************************************************/

using Dapper;
using KyoboChatServer.Models;
using Oracle.ManagedDataAccess.Client;
using System.Data;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// ✅ 공지사항 서비스
    /// - 공지사항 생성, 조회, 상세검색 기능을 제공
    /// </summary>
    public class NoticeService
    {
        private readonly string _connStr; // Oracle DB 연결 문자열

        // ✅ 생성자 (DI)
        public NoticeService(IConfiguration config)
        {
            _connStr = config.GetConnectionString("OracleDb");
        }

        /* ===========================================================
         * 📝 공지사항 등록 (Stored Procedure: SP_INSERT_NOTICE)
         * -----------------------------------------------------------
         * 1️⃣ 제목, 내용, 작성자 정보를 전달받음
         * 2️⃣ SP_INSERT_NOTICE 호출하여 신규 NOTICE_ID 반환
         * =========================================================== */
        public async Task<string> InsertNoticeAsync(string title, string content, string createdBy)
        {
            using var conn = new OracleConnection(_connStr);
            await conn.OpenAsync();

            using var cmd = new OracleCommand("SP_INSERT_NOTICE", conn)
            {
                CommandType = CommandType.StoredProcedure
            };

            // IN 파라미터
            cmd.Parameters.Add("P_TITLE", OracleDbType.Varchar2, 200).Value = title ?? (object)DBNull.Value;
            cmd.Parameters.Add("P_CONTENT", OracleDbType.Clob).Value = content;
            cmd.Parameters.Add("P_CREATED_BY", OracleDbType.Varchar2, 50).Value = createdBy ?? (object)DBNull.Value;

            // OUT 파라미터
            cmd.Parameters.Add("P_NOTICE_ID", OracleDbType.Varchar2, 32).Direction = ParameterDirection.Output;

            await cmd.ExecuteNonQueryAsync();

            // ✅ 신규 공지 ID 반환
            return cmd.Parameters["P_NOTICE_ID"].Value?.ToString() ?? string.Empty;
        }

        /* ===========================================================
         * 📋 공지사항 목록 조회 (페이지네이션 지원)
         * -----------------------------------------------------------
         * 1️⃣ Oracle ROWNUM 기반 페이징
         * 2️⃣ 최신순 정렬 (CREATED_AT DESC)
         * =========================================================== */
        public async Task<IEnumerable<Notice>> GetNoticesAsync(int page, int limit)
        {
            using var conn = new OracleConnection(_connStr);
            await conn.OpenAsync();

            string sql = @"
                SELECT NOTICE_ID, TITLE, CONTENT, CREATED_BY, CREATED_AT
                  FROM (
                        SELECT n.*, ROW_NUMBER() OVER (ORDER BY CREATED_AT DESC) AS RN
                          FROM NOTICES n
                       )
                 WHERE RN BETWEEN :StartRow AND :EndRow
                 ORDER BY RN";

            int startRow = page * limit + 1;
            int endRow = (page + 1) * limit;

            return await conn.QueryAsync<Notice>(sql, new
            {
                StartRow = startRow,
                EndRow = endRow
            });
        }

        /* ===========================================================
         * 🔍 공지사항 단건 조회
         * -----------------------------------------------------------
         * 1️⃣ NOTICE_ID로 단일 공지 조회
         * 2️⃣ 작성자 정보 포함 반환
         * =========================================================== */
        public async Task<Notice> SearchNoticeAsync(string noticeId)
        {
            using var conn = new OracleConnection(_connStr);
            await conn.OpenAsync();

            string sql = @"
                SELECT n.NOTICE_ID,
                       n.TITLE,
                       n.CONTENT,
                       n.CREATED_AT,
                       n.CREATED_BY AS Created_By
                  FROM NOTICES n
                 WHERE n.NOTICE_ID = :NoticeId";

            var notice = await conn.QueryFirstOrDefaultAsync<Notice>(sql, new { NoticeId = noticeId });
            return notice;
        }
    }
}