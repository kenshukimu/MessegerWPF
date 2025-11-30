/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : FileController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 채팅방 내 파일 업로드, 다운로드, 목록 조회를 담당하는 컨트롤러
 *  - 주요 기능:
 *      ① 파일 업로드 (채팅방별 저장 경로 구분)
 *      ② 파일 목록 조회 (채팅방별)
 *      ③ 파일 다운로드
 * 
 * Dependencies :
 *  - FileService : 파일 저장 및 조회 로직을 담당하는 서비스 클래스
 *  - IFormFile : ASP.NET Core 기본 파일 업로드 인터페이스
 * 
 * Authorization :
 *  - [Authorize] : JWT 인증 필요 (로그인 사용자만 접근 가능)
 *****************************************************************************************/

using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oracle.ManagedDataAccess.Client;
using System.IO;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize] // ✅ 모든 파일 API는 인증 필요
    public class FileController : ControllerBase
    {
        private readonly FileService _fileService; // 파일 관리 서비스

        // ✅ 생성자 (DI)
        public FileController(FileService fileService)
        {
            _fileService = fileService;
        }

        /**********************************************
         * 파일 업로드
         * - 채팅방 ID(roomId), 업로더 ID(uploaderId)별 폴더 구조 관리
         * - 파일이 비어있으면 오류 반환
         * - 성공 시 저장 경로 반환
         * 
         * 예시:
         *   POST /api/file/upload/ROOM123/user01
         **********************************************/
        [HttpPost("upload/{roomId}/{uploaderId}")]
        public async Task<IActionResult> UploadFile(string roomId, string uploaderId, [FromForm] IFormFile file)
        {
            string uploadPath = Path.Combine(
                               Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                               "ZtoChatServer", "uploads", "chatFiles",
                               DateTime.Now.ToString("yyyy-MM-dd")); // 오늘 날짜 폴더
            Directory.CreateDirectory(uploadPath);


            if (file == null || file.Length == 0)
                return BadRequest("빈 파일입니다.");

            var fileId = await _fileService.SaveFileAsync(uploadPath, roomId, uploaderId, file);
            return Ok(new { message = "업로드 완료", fileId });
        }

        /**********************************************
         * 파일 목록 조회
         * - 특정 채팅방의 업로드된 파일 리스트 반환
         * 
         * 예시:
         *   GET /api/file/list/ROOM123
         **********************************************/
        //[HttpGet("list/{roomId}")]
        //public async Task<IActionResult> GetFiles(string roomId)
        //{
        //    var files = await _fileService.GetFilesAsync(roomId);
        //    return Ok(files);
        //}

        /**********************************************
         * 파일 다운로드
         * - 저장 경로 기반 물리 파일 다운로드
         * - 존재하지 않는 경우 404 반환
         * 
         * 예시:
         *   GET /api/file/download?path=D:\Uploads\ROOM123\file.pdf
         **********************************************/
        /*[HttpGet("download")]
        public IActionResult DownloadFile([FromQuery] string path)
        {
            if (!System.IO.File.Exists(path))
                return NotFound();

            var fileName = Path.GetFileName(path);
            var mimeType = "application/octet-stream"; // 기본 MIME 타입
            return PhysicalFile(path, mimeType, fileName);
        }*/

        [HttpGet("download/{fileId:long}")]
        public async Task<IActionResult> DownloadFile(long fileId)
        {
            try
            {
                var (stream, fileName, contentType) = await _fileService.GetFileStreamAsync(fileId);
                return File(stream, contentType, fileName); // ✅ ControllerBase.File() 사용 가능
            }
            catch (FileNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
        }
    }
}