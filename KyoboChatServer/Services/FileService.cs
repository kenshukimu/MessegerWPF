/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : FileService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 채팅방 내 파일 업로드 및 메타데이터 관리를 담당하는 서비스 클래스
 *  - 주요 기능:
 *      ① 파일 저장 (서버 로컬 디렉터리 + DB 메타 등록)
 *      ② 채팅방별 업로드 파일 목록 조회
 * 
 * Characteristics :
 *  - 실제 파일은 서버 경로: {ContentRootPath}/Uploads/ 에 저장
 *  - 파일 메타 정보(파일명, 경로, 사이즈, 업로더 등)는 Oracle DB에 저장
 * 
 * Database :
 *  - SP_INSERT_FILE : 파일 메타데이터 등록
 *  - SP_GET_FILES   : 채팅방별 파일 목록 조회
 * 
 * Dependencies :
 *  - OracleDapperContext : DB 연결 관리
 *  - OracleDynamicParameters : Oracle Stored Procedure 파라미터 매핑 유틸
 *  - IWebHostEnvironment : 서버 물리 경로(ContentRootPath) 확인용
 *  - Dapper              : 쿼리 매핑
 * 
 * Used by :
 *  - FileController (파일 업로드, 목록 조회 API)
 *****************************************************************************************/

using Dapper;
using Dapper.Oracle;
using KyoboChatServer.Data;
using KyoboChatServer.Models;
using Oracle.ManagedDataAccess.Client;
using System.Data;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// ✅ 파일 관리 서비스
    /// - 서버 파일 저장 및 Oracle DB 메타데이터 관리 기능을 제공
    /// </summary>
    public class FileService
    {
        private readonly OracleDapperContext _context;
        private readonly IWebHostEnvironment _env;

        // ✅ 생성자 (DI)
        public FileService(OracleDapperContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        /**********************************************
         * 📁 업로드 경로 생성
         * - 서버 루트의 /Uploads 디렉토리 확인 후 존재하지 않으면 생성
         **********************************************/
        /*private string GetUploadPath(string fileName)
        {
            var uploadDir = Path.Combine(_env.ContentRootPath, "Uploads");
            if (!Directory.Exists(uploadDir))
                Directory.CreateDirectory(uploadDir);

            return Path.Combine(uploadDir, fileName);
        }*/

        /**********************************************
         * ⬆️ 파일 업로드 및 DB 저장
         * -----------------------------------------------------------
         * 1️⃣ 실제 파일을 서버 경로에 저장
         * 2️⃣ Stored Procedure (SP_INSERT_FILE)로 DB 메타데이터 등록
         * 
         * 예시:
         *   roomId: "ROOM001"
         *   uploaderId: "user01"
         *   file: test.pdf
         **********************************************/
        public async Task<long> SaveFileAsync(string uploadPath, string roomId, string uploaderId, IFormFile file)
        {
            // 1️⃣ 폴더 구조 구성
            string roomDir = Path.Combine(uploadPath, roomId);
            string userDir = Path.Combine(roomDir, uploaderId);
            Directory.CreateDirectory(userDir);

            // 2️⃣ 실제 저장 경로
            string fileName = $"{Path.GetFileName(file.FileName)}";
            string savePath = Path.Combine(userDir, fileName);

            // 3️⃣ 파일 저장
            using (var stream = new FileStream(savePath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            // 4️⃣ DB Insert
            using var conn = (OracleConnection)_context.CreateConnection();

            await conn.OpenAsync();
            // ✅ 명시적 트랜잭션 시작
            using var tran = conn.BeginTransaction();

            try
            {
                // ✅ SEQ_CHAT_FILES.NEXTVAL 미리 추출
                var fileId = await conn.ExecuteScalarAsync<long>("SELECT SEQ_CHAT_FILES.NEXTVAL FROM DUAL");

                string sql = @"
                        INSERT INTO CHAT_FILES (FILE_ID, ROOM_ID, UPLOADER_ID, FILE_NAME, FILE_PATH, FILE_SIZE, CONTENT_TYPE)
                        VALUES (:FILE_ID, :ROOM_ID, :UPLOADER_ID, :FILE_NAME, :FILE_PATH, :FILE_SIZE, :CONTENT_TYPE)";

                var param = new
                {
                    FILE_ID = fileId,
                    ROOM_ID = roomId,
                    UPLOADER_ID = uploaderId,
                    FILE_NAME = fileName,
                    FILE_PATH = savePath,
                    FILE_SIZE = file.Length,
                    CONTENT_TYPE = file.ContentType
                };

                await conn.ExecuteAsync(sql, param, tran);

                tran.Commit();

                // 5️⃣ 반환 URL
                //string downloadUrl = $"/api/file/download?path={Uri.EscapeDataString(savePath)}";
                //return downloadUrl;
                return fileId; // ✅ 이제 FILE_ID 반환
            }
            catch (Exception ex)
            {
                tran.Rollback();
                Console.WriteLine($"❌ SaveFileAsync 실패: {ex.Message}");
                throw;
            }
        }

        /**********************************************
         * 📂 채팅방별 파일 목록 조회
         * -----------------------------------------------------------
         * - Stored Procedure: SP_GET_FILES
         * - 반환 모델: FileMeta (파일명, 경로, 크기, 업로더 등)
         * 
         * 예시:
         *   GET /api/file/list/{roomId}
         **********************************************/
        //public async Task<IEnumerable<FileMeta>> GetFilesAsync(string roomId)
        //{
        //    using (var conn = (OracleConnection)_context.CreateConnection())
        //    {
        //        var p = new OracleDynamicParameters();
        //        p.Add("P_ROOM_ID", roomId, OracleMappingType.Varchar2, ParameterDirection.Input);
        //        p.Add("P_CURSOR", dbType: OracleMappingType.RefCursor, direction: ParameterDirection.Output);

        //        var result = await conn.QueryAsync<FileMeta>(
        //            "SP_GET_FILES", p, commandType: CommandType.StoredProcedure);
        //        return result;
        //    }
        //}

        public async Task<(Stream Stream, string FileName, string ContentType)> GetFileStreamAsync(long fileId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            var file = await conn.QueryFirstOrDefaultAsync<dynamic>(@"
                        SELECT FILE_NAME, FILE_PATH, CONTENT_TYPE 
                          FROM CHAT_FILES 
                         WHERE FILE_ID = :FILE_ID", new { FILE_ID = fileId });

            if (file == null)
                throw new FileNotFoundException("파일 정보를 찾을 수 없습니다.");

            string path = file.FILE_PATH;
            if (!System.IO.File.Exists(path))
                throw new FileNotFoundException("서버에 파일이 없습니다.");

            string contentType = file.CONTENT_TYPE ?? GetMimeType(file.FILE_NAME);
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            return (stream, file.FILE_NAME, contentType);
        }


        // ✅ 확장자 기반 MIME 타입 판별
        private static string GetMimeType(string fileName)
        {
            var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
            return ext switch
            {
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".gif" => "image/gif",
                ".bmp" => "image/bmp",
                ".pdf" => "application/pdf",
                ".txt" => "text/plain",
                ".zip" => "application/zip",
                _ => "application/octet-stream"
            };
        }
    }
}