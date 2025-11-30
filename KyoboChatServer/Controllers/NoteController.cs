/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : NoteController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 사내 메신저 시스템의 쪽지(Notes) 기능을 담당하는 컨트롤러
 *  - 주요 기능:
 *      ① 쪽지 전송 (본문 + 첨부파일 저장)
 *      ② 쪽지 상세 조회 (본문 + 첨부파일 + 수신자 목록)
 *      ③ 첨부파일 다운로드
 *      ④ 받은 쪽지 / 보낸 쪽지 목록 조회 (페이지네이션 지원)
 *      ⑤ 검색 조건 기반 쪽지 목록 조회
 * 
 * Dependencies :
 *  - NoteService : 쪽지 관련 DB 및 파일 연동 서비스
 *  - NoteFormDto, NoteCreateDto, NoteFileDto, SearchCriteria : 데이터 모델
 * 
 * Authorization :
 *  - [Authorize] : JWT 인증 필요 (로그인된 사용자만 접근 가능)
 *****************************************************************************************/

using KyoboChatServer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NoteController : ControllerBase
{
    private readonly NoteService _noteService; // ✅ 쪽지 처리 서비스

    // ✅ 생성자 (DI)
    public NoteController(NoteService noteService)
    {
        _noteService = noteService;
    }

    /**********************************************
     * 📩 쪽지 보내기 (본문 + 첨부파일)
     * - formData 방식 전송 (Note JSON + Files[])
     * - 업로드 파일은 "uploads/notes/{NoteId}" 경로에 저장
     * 
     * 예시:
     *   POST /api/note/send
     **********************************************/
    [HttpPost("send")]
    public async Task<IActionResult> Send([FromForm] NoteFormDto formDto)
    {
        // 본문 JSON → DTO 변환
        var note = JsonConvert.DeserializeObject<NoteCreateDto>(formDto.Note);
        var noteId = await _noteService.SendNoteAsync(note);

        // 업로드 디렉토리 생성
        //string uploadPath = Path.Combine("uploads", "notes", noteId.ToString());
        //Directory.CreateDirectory(uploadPath);

        string uploadPath = Path.Combine(
                               Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                               "ZtoChatServer", "uploads", "NoteFiles",
                               DateTime.Now.ToString("yyyy-MM-dd")); // 오늘 날짜 폴더
        Directory.CreateDirectory(uploadPath);

        // 첨부파일 처리
        foreach (var file in formDto.Files ?? Enumerable.Empty<IFormFile>())
        {
            //if (file.Length > 0)
            if (file.Length > 0 && !string.Equals(file.FileName, "empty.txt", StringComparison.OrdinalIgnoreCase))
            {
                var savePath = Path.Combine(uploadPath, file.FileName);
                using var stream = new FileStream(savePath, FileMode.Create);
                await file.CopyToAsync(stream);

                await _noteService.InsertNoteFileAsync(new NoteFileDto
                {
                    NoteId = noteId,
                    UploaderId = note.SenderId,
                    FileName = file.FileName,
                    FilePath = savePath,
                    FileSize = file.Length
                });
            }
        }

        return Ok(new { NoteId = noteId });
    }

    /**********************************************
     * 📖 쪽지 상세 조회
     * - 본문 + 첨부파일 + 수신자 목록
     * 
     * 예시:
     *   POST /api/note/detail
     **********************************************/
    [HttpPost("detail")]
    public async Task<IActionResult> Detail([FromBody] NoteDetailRequest req)
    {
        var (note, files) = await _noteService.GetNoteWithFilesAsync(req.NoteId, req.Flg, req.UserId);
        if (note == null)
            return NotFound();

        var recipients = await _noteService.GetNoteRecipientsAsync(req.NoteId);
        return Ok(new { note, files, recipients });
    }

    /**********************************************
     * 📎 첨부파일 다운로드
     * 
     * 예시:
     *   GET /api/note/file/{fileId}
     **********************************************/
    [HttpGet("file/{fileId}")]
    public async Task<IActionResult> DownloadFile(string fileId)
    {
        var file = await _noteService.GetNoteFileAsync(fileId);
        if (file == null || !System.IO.File.Exists(file.FilePath))
            return NotFound();

        var stream = new FileStream(file.FilePath, FileMode.Open, FileAccess.Read);
        return File(stream, "application/octet-stream", file.FileName);
    }

    /**********************************************
     * 📥 받은 쪽지 목록 (페이지네이션 적용)
     * - 최신순 정렬
     * 
     * 예시:
     *   GET /api/note/received/{userId}?page=0&limit=10
     **********************************************/
    [HttpGet("received/{userId}")]
    public async Task<IActionResult> Received(string userId, int page = 0, int limit = 10)
    {
        var list = await _noteService.GetReceivedNotesAsync(userId);

        var ordered = list.OrderByDescending(n => n.SentAt); // 최신순 정렬
        var paged = ordered.Skip(page * limit).Take(limit).ToList();

        return Ok(paged);
    }

    /**********************************************
     * 📤 보낸 쪽지 목록 (페이지네이션 지원)
     * 
     * 예시:
     *   GET /api/note/sent/{userId}?page=0&limit=10
     **********************************************/
    [HttpGet("sent/{userId}")]
    public async Task<IActionResult> Sent(string userId, int page = 0, int limit = 10)
    {
        string userName = User.Identity?.Name ?? "나";
        var list = await _noteService.GetSentNotesAsync(userId, userName, page, limit);
        return Ok(list);
    }

    /**********************************************
     * 📥 받은 쪽지 검색 (조건 기반)
     * - 검색 조건: 제목, 보낸이, 날짜 등
     * - 최신순 정렬
     **********************************************/
    [HttpPost("receivedCriteria")]
    public async Task<IActionResult> ReceivedCriteria([FromBody] SearchCriteria searchDto)
    {
        var list = await _noteService.GetReceivedCriteriaNotesAsync(searchDto);
        var ordered = list.OrderByDescending(n => n.SentAt);
        return Ok(ordered);
    }

    /**********************************************
     * 📤 보낸 쪽지 검색 (조건 기반)
     * - 검색 조건: 제목, 수신자, 날짜 등
     * - 최신순 정렬
     **********************************************/
    [HttpPost("sentCriteria")]
    public async Task<IActionResult> SentCriteria([FromBody] SearchCriteria searchDto)
    {
        var list = await _noteService.GetSentCriteriaNotesAsync(searchDto);
        var ordered = list.OrderByDescending(n => n.SentAt);
        return Ok(ordered);
    }

    /**********************************************
     * ⭐ 중요표시(즐겨찾기) 설정/해제
     * - 수신자별로 중요표시 상태를 DB에 반영
     * 
     * 예시:
     *   POST /api/note/favorite
     *   Body: { "noteId": 123, "receiverId": "kimhs", "favorite": true }
     **********************************************/
    [HttpPost("favorite")]
    public async Task<IActionResult> ToggleFavorite([FromBody] FavoriteDto dto)
    {
        if (dto == null || string.IsNullOrEmpty(dto.ReceiverId))
            return BadRequest("Invalid request.");

        try
        {
            await _noteService.UpdateFavoriteAsync(dto.NoteId, dto.ReceiverId, dto.Favorite);
            return Ok(new { success = true });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { success = false, message = ex.Message });
        }
    }

    [HttpPost("sent/favorite")]
    public async Task<IActionResult> ToggleSentFavorite([FromBody] FavoriteDto dto)
    {
        if (dto == null || dto.NoteId <= 0)
            return BadRequest("Invalid request.");

        try
        {
            await _noteService.UpdateSentFavoriteAsync(dto.NoteId, dto.Favorite);
            return Ok(new { success = true });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { success = false, message = ex.Message });
        }
    }
}