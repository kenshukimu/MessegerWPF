/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : UserService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 사용자(User) 관리 및 인증 관련 핵심 비즈니스 로직을 담당하는 서비스 클래스
 *  - 주요 기능:
 *      ① 로그인 및 비밀번호 해시 검증 (SHA-256)
 *      ② 사용자 등록 / 수정 / 삭제 (CRUD)
 *      ③ SignalR 연결 관리 (USER_CONNECTIONS)
 *      ④ 사용자 상세 조회 (부서명, 직책명 조인)
 *      ⑤ 비밀번호 변경 (현재 비밀번호 검증 포함)
 * 
 * Database :
 *  - USERS, USER_CONNECTIONS, CODES, DEPARTMENTS
 *  - 주요 Stored Procedure:
 *      • SP_LOGIN_USER : 로그인 검증
 * 
 * Dependencies :
 *  - OracleDapperContext : Oracle DB 연결 관리
 *  - Dapper + Dapper.Oracle : Query 매핑 및 파라미터 처리
 *  - CryptoHelper : SHA-256 해시 함수
 * 
 * Used by :
 *  - AuthController (로그인 처리)
 *  - UserController (CRUD, 연결 관리 API)
 *****************************************************************************************/

using Dapper;
using Dapper.Oracle;
using KyoboChatClient.Helper;
using KyoboChatServer.Data;
using KyoboChatServer.Models;
using Oracle.ManagedDataAccess.Client;
using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// ✅ 사용자 서비스
    /// - 로그인, CRUD, 연결 관리 등 사용자 관련 로직 처리
    /// </summary>
    public class UserService
    {
        private readonly OracleDapperContext _context; // DB 컨텍스트

        // ✅ 생성자 (DI)
        public UserService(OracleDapperContext context)
        {
            _context = context;
        }

        /* ===========================================================
         * 🔐 사용자 로그인
         * -----------------------------------------------------------
         * 1️⃣ 입력된 비밀번호를 SHA-256으로 해시 (단, 초기값 "1" 예외)
         * 2️⃣ SP_LOGIN_USER 호출 → 사용자 존재 여부 확인
         * =========================================================== */
        public async Task<User?> LoginAsync(string userId, string password)
        {
            using var conn = _context.CreateConnection();

            var hashPassword = password;
            if (!password.Equals("1"))
                hashPassword = CryptoHelper.ToSha256Hash(password); // 해시 변환

            var p = new OracleDynamicParameters();
            p.Add("P_USER_ID", userId, OracleMappingType.Varchar2, ParameterDirection.Input);
            p.Add("P_PASSWORD", hashPassword, OracleMappingType.Varchar2, ParameterDirection.Input);
            p.Add("P_CURSOR", dbType: OracleMappingType.RefCursor, direction: ParameterDirection.Output);

            var result = await conn.QueryAsync<User>(
                "SP_LOGIN_USER",
                p,
                commandType: CommandType.StoredProcedure
            );

            return result.FirstOrDefault();
        }

        /* ===========================================================
         * 💾 Refresh Token 저장
         * -----------------------------------------------------------
         * - 로그인 성공 시 새 RefreshToken 발급 후 DB에 저장
         * =========================================================== */
        public async Task SaveRefreshTokenAsync(
            string userId,
            string refreshToken,
            DateTime expiresAt,
            string ip,
            string userAgent)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            // 🔒 토큰 해시화 (보안상 평문 저장 금지)
            string hashed = ComputeSha256Hash(refreshToken);

            string sql = @"
                INSERT INTO USER_TOKENS 
                    (USER_ID, REFRESH_TOKEN, EXPIRES_AT, IP_ADDRESS, USER_AGENT)
                VALUES 
                    (:UserId, :Token, :ExpiresAt, :Ip, :UserAgent)";

            await conn.ExecuteAsync(sql, new
            {
                UserId = userId,
                Token = hashed,
                ExpiresAt = expiresAt,
                Ip = ip ?? "",
                UserAgent = userAgent ?? ""
            });
        }

        /* ===========================================================
         * 🔍 Refresh Token 검증
         * -----------------------------------------------------------
         * - 유효기간과 폐기 여부를 확인
         * =========================================================== */
        public async Task<string?> ValidateRefreshTokenAsync(string refreshToken)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string hashed = ComputeSha256Hash(refreshToken);

            string sql = @"
                SELECT USER_ID 
                  FROM USER_TOKENS
                 WHERE REFRESH_TOKEN = :Token
                   AND IS_REVOKED = 'N'
                   AND EXPIRES_AT > SYSDATE";

            return await conn.ExecuteScalarAsync<string?>(sql, new { Token = hashed });
        }

        /* ===========================================================
         * 🚫 토큰 무효화 (로그아웃 등)
         * =========================================================== */
        public async Task RevokeTokenAsync(string refreshToken)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string hashed = ComputeSha256Hash(refreshToken);

            string sql = @"
                UPDATE USER_TOKENS
                   SET IS_REVOKED = 'Y',
                       REVOKED_AT = SYSDATE
                 WHERE REFRESH_TOKEN = :Token";
            await conn.ExecuteAsync(sql, new { Token = hashed });
        }

        /* ===========================================================
         * 🔐 SHA-256 해시 유틸리티
         * =========================================================== */
        private static string ComputeSha256Hash(string input)
        {
            using var sha256 = SHA256.Create();
            var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(input));
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }

        /* ===========================================================
         * 🔗 SignalR 연결 등록
         * -----------------------------------------------------------
         * - 사용자 접속 시 USER_CONNECTIONS 테이블에 등록
         * =========================================================== */
        //public async Task RegisterConnectionAsync(string userId, string connectionId)
        //{
        //    using var conn = (OracleConnection)_context.CreateConnection();
        //    string sql = @"
        //        INSERT INTO USER_CONNECTIONS (USER_ID, CONNECTION_ID, LAST_CONNECTED_AT)
        //        VALUES (:UserId, :ConnId, SYSDATE)";
        //    await conn.ExecuteAsync(sql, new { UserId = userId, ConnId = connectionId });
        //}
        public async Task RegisterConnectionAsync(string userId, string connectionId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            // 1) 기존 연결 모두 삭제
            await conn.ExecuteAsync(
                "DELETE FROM USER_CONNECTIONS WHERE USER_ID = :UserId",
                new { UserId = userId }
            );

            // 2) 새로운 연결만 추가
            await conn.ExecuteAsync(@"
                INSERT INTO USER_CONNECTIONS (USER_ID, CONNECTION_ID, LAST_CONNECTED_AT)
                VALUES (:UserId, :ConnId, SYSDATE)",
                new { UserId = userId, ConnId = connectionId });
        }

        /* ===========================================================
         * ❌ SignalR 연결 제거
         * =========================================================== */
        public async Task RemoveConnectionAsync(string userId, string connectionId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"DELETE FROM USER_CONNECTIONS WHERE USER_ID = :UserId AND CONNECTION_ID = :ConnId";
            await conn.ExecuteAsync(sql, new { UserId = userId, ConnId = connectionId });
        }

        /* ===========================================================
         * 📡 사용자 연결 정보 조회
         * -----------------------------------------------------------
         * - 특정 사용자 ID 리스트에 대한 ConnectionId 목록 반환
         * =========================================================== */
        public async Task<IEnumerable<string>> GetUserConnectionsAsync(IEnumerable<string> userIds)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"SELECT CONNECTION_ID FROM USER_CONNECTIONS WHERE USER_ID IN :UserIds";
            return await conn.QueryAsync<string>(sql, new { UserIds = userIds });
        }

        /* ===========================================================
         * 👥 현재 접속 중인 사용자 목록 조회
         * =========================================================== */
        public async Task<IEnumerable<string>> GetOnlineUsersAsync()
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"SELECT DISTINCT USER_ID FROM USER_CONNECTIONS ORDER BY USER_ID";
            return await conn.QueryAsync<string>(sql);
        }

        /* ===========================================================
         * 📋 사용자 목록 조회 (단건 or 전체)
         * =========================================================== */
        public async Task<IEnumerable<User>> GetUsersAsync(string? userId = null)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"
                SELECT USER_ID, USER_NAME, DEPT_ID, POSITION_CD, TITLE_CD,
                       EMAIL, PHONE, H_PHONE, IS_ACTIVE
                  FROM USERS
                 WHERE (:UserId IS NULL OR USER_ID = :UserId)
                 ORDER BY USER_ID";
            return await conn.QueryAsync<User>(sql, new { UserId = userId });
        }

        /* ===========================================================
         * 📄 사용자 상세 조회 (부서명/직급명 포함)
         * -----------------------------------------------------------
         * - CODES, DEPARTMENTS 테이블을 조인하여 부서 전체 경로, 직급/직책명 조회
         * =========================================================== */
        public async Task<UserDetail> GetUserDetailAsync(string? userId = null)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"
                SELECT 
                    U.USER_ID,
                    U.USER_NAME,
                    U.DEPT_ID,
                    (
                        SELECT LISTAGG(D.DEPT_NAME, ' > ') WITHIN GROUP (ORDER BY LEVEL DESC)
                          FROM DEPARTMENTS D
                         START WITH D.DEPT_ID = U.DEPT_ID
                       CONNECT BY PRIOR D.PARENT_DEPT = D.DEPT_ID
                    ) AS Dept_Nm,
                    U.POSITION_CD,
                    (SELECT C.CODE_NAME FROM CODES C WHERE C.GROUP_ID = 'POSITION' AND C.CODE_ID = U.POSITION_CD) AS Position_Nm,
                    U.TITLE_CD,
                    (SELECT C.CODE_NAME FROM CODES C WHERE C.GROUP_ID = 'TITLE' AND C.CODE_ID = U.TITLE_CD) AS Title_Nm,
                    U.EMAIL,
                    U.PHONE,
                    U.H_PHONE,
                    U.IS_ACTIVE
                  FROM USERS U
                 WHERE U.IS_ACTIVE = 'Y' 
                   AND U.USER_ID = :UserId";
            return await conn.QuerySingleOrDefaultAsync<UserDetail>(sql, new { UserId = userId });
        }

        /* ===========================================================
         * ➕ 사용자 등록
         * -----------------------------------------------------------
         * - 비밀번호 초기값 “1”로 설정
         * - IS_ACTIVE = 'Y'
         * =========================================================== */
        public async Task<int> AddUserAsync(User user)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"
                INSERT INTO USERS 
                    (USER_ID, USER_NAME, DEPT_ID, POSITION_CD, TITLE_CD, EMAIL, PHONE, H_PHONE, PASSWORD_HASH, IS_ACTIVE)
                VALUES 
                    (:UserId, :UserName, :DeptId, :PositionCd, :TitleCd, :Email, :Phone, :H_Phone, :Password, :IsActive)";
            return await conn.ExecuteAsync(sql, new
            {
                UserId = user.User_Id,
                UserName = user.User_Name,
                DeptId = user.Dept_Id,
                PositionCd = user.Position_Cd,
                TitleCd = user.Title_Cd,
                Email = user.Email,
                Phone = user.Phone,
                H_Phone = user.H_Phone,
                Password = "1",
                IsActive = "Y"
            });
        }

        /* ===========================================================
         * ✏️ 사용자 정보 수정
         * =========================================================== */
        public async Task<int> UpdateUserAsync(User user)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"
                UPDATE USERS 
                   SET USER_NAME   = :UserName,
                       DEPT_ID     = :DeptId,
                       POSITION_CD = :PositionCd,
                       TITLE_CD    = :TitleCd,
                       EMAIL       = :Email,
                       PHONE       = :Phone,
                       H_PHONE     = :H_Phone,
                       IS_ACTIVE   = :IsActive,
                       PASSWORD_HASH = :Password
                 WHERE USER_ID = :UserId";
            return await conn.ExecuteAsync(sql, new
            {
                UserId = user.User_Id,
                UserName = user.User_Name,
                DeptId = user.Dept_Id,
                PositionCd = user.Position_Cd,
                TitleCd = user.Title_Cd,
                Email = user.Email,
                Phone = user.Phone,
                H_Phone = user.H_Phone,
                IsActive = "Y",
                Password = "1"
            });
        }

        public async Task<int> UpdateUserNotPasswordAsync(User user)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"
                UPDATE USERS 
                   SET USER_NAME   = :UserName,
                       DEPT_ID     = :DeptId,
                       POSITION_CD = :PositionCd,
                       TITLE_CD    = :TitleCd,
                       EMAIL       = :Email,
                       PHONE       = :Phone,
                       H_PHONE     = :H_Phone,
                       IS_ACTIVE   = :IsActive
                 WHERE USER_ID = :UserId";
            return await conn.ExecuteAsync(sql, new
            {
                UserId = user.User_Id,
                UserName = user.User_Name,
                DeptId = user.Dept_Id,
                PositionCd = user.Position_Cd,
                TitleCd = user.Title_Cd,
                Email = user.Email,
                Phone = user.Phone,
                H_Phone = user.H_Phone,
                IsActive = "Y"
            });
        }

        /* ===========================================================
         * 🗑 사용자 삭제
         * =========================================================== */
        public async Task<int> DelUsersAsync(string userId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            string sql = @"DELETE FROM USERS WHERE USER_ID = :UserId";
            return await conn.ExecuteAsync(sql, new { UserId = userId });
        }

        /* ===========================================================
         * 🔑 비밀번호 변경
         * -----------------------------------------------------------
         * 1️⃣ 현재 비밀번호 해시 검증
         * 2️⃣ SHA-256으로 새 비밀번호 해싱 후 업데이트
         * =========================================================== */
        public async Task<bool> ChangePasswordAsync(string userId, string currentPassword, string newPassword)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            // 1️. 현재 비밀번호 조회
            var dbHash = await conn.ExecuteScalarAsync<string>(
                "SELECT PASSWORD_HASH FROM USERS WHERE USER_ID = :UserId", new { UserId = userId });

            if (dbHash == null) return false;

            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var currentHash = BitConverter.ToString(
                sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(currentPassword))
            ).Replace("-", "").ToLower();

            if (dbHash != "1" && dbHash != currentHash)
                return false;

            // 2️. 새 비밀번호 해시 생성
            var newHash = BitConverter.ToString(
                sha256.ComputeHash(System.Text.Encoding.UTF8.GetBytes(newPassword))
            ).Replace("-", "").ToLower();

            // 3️. 업데이트
            string updateSql = @"UPDATE USERS SET PASSWORD_HASH = :PasswordHash WHERE USER_ID = :UserId";
            int rows = await conn.ExecuteAsync(updateSql, new { PasswordHash = newHash, UserId = userId });
            return rows > 0;
        }
    }
}