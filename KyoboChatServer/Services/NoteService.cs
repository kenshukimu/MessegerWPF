using Dapper;
using KyoboChatClient.Helper;
using KyoboChatServer.Models;
using KyoboChatServer.Services;
using Oracle.ManagedDataAccess.Client;
using System.Data;
using System.Security.Cryptography;

public class NoteService
{
    private readonly string _connStr;
    //private readonly string _uploadRoot = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "uploads", "notes");
    private readonly RsaKeyService _rsaKeyService;

    public NoteService(IConfiguration config, RsaKeyService rsaKeyService)
    {
        _connStr = config.GetConnectionString("OracleDb");
        _rsaKeyService = rsaKeyService;
    }

    // 📌 쪽지 전송 (SP_SEND_NOTE)
    public async Task<long> SendNoteAsync(NoteCreateDto note)
    {

        using var conn = new OracleConnection(_connStr);
        await conn.OpenAsync();
        /*
       // 1. NOTE 본문 생성
       using (var cmd = new OracleCommand("SP_SEND_NOTE", conn))
       {
           cmd.CommandType = CommandType.StoredProcedure;

           cmd.Parameters.Add("P_SENDER_ID", OracleDbType.Varchar2, 50).Value = note.SenderId;
           cmd.Parameters.Add("P_TITLE", OracleDbType.Varchar2, 200).Value = note.Title;


           // 1) 서버에서 AES 키/IV 생성 및 메시지 암호화
           var (cipherText, aesKey, iv) = CryptoHelper.EncryptWithNewKey(note.Content);

           // 2) 세션키+IV를 서버 자체 RSA 공개키로 암호화
           // 👉 서버 자신이 공개키와 개인키 둘 다 보유
           RSAParameters serverPublicKey = _rsaKeyService.GetPublicKey();

           byte[] encryptedKeyIv = CryptoHelper.EncryptKeyAndIV(aesKey, iv, serverPublicKey);

           //cmd.Parameters.Add("P_KEY_IV", Convert.ToBase64String(encryptedKeyIv)); // 세션키+IV 암호화값

           var base64KeyIv = Convert.ToBase64String(encryptedKeyIv);
           Console.WriteLine($"[Before insert] keyIv length={base64KeyIv.Length}");


           cmd.Parameters.Add("P_KEY_IV", OracleDbType.Clob).Value = base64KeyIv;
           //cmd.Parameters.Add("P_CONTENT", OracleDbType.Clob).Value = note.Content ?? "";
           cmd.Parameters.Add("P_CONTENT", OracleDbType.Clob).Value = cipherText ?? "";

           var outParam = new OracleParameter("P_NOTE_ID", OracleDbType.Decimal)
           {
               Direction = ParameterDirection.Output
           };
           cmd.Parameters.Add(outParam);

           await cmd.ExecuteNonQueryAsync();

           var noteId = Convert.ToInt64(((OracleDecimal)outParam.Value).Value);

           // 2. 수신자 저장 (다수)
           //foreach (var receiverId in note.ReceiverIds)
           //{
           //    using var cmd2 = new OracleCommand("SP_ADD_NOTE_RECIPIENT", conn)
           //    {
           //        CommandType = CommandType.StoredProcedure
           //    };
           //    cmd2.Parameters.Add("P_NOTE_ID", OracleDbType.Decimal).Value = noteId;
           //    cmd2.Parameters.Add("P_RECEIVER_ID", OracleDbType.Varchar2, 50).Value = receiverId;
           //    await cmd2.ExecuteNonQueryAsync();
           //}

           foreach (var receiverId in note.ReceiverIds)
           {
               using var cmd2 = conn.CreateCommand();
               cmd2.CommandText = @"
                       INSERT INTO NOTE_RECIPIENTS (NOTE_ID, RECEIVER_ID, IS_READ, READ_AT)
                       VALUES (:NOTE_ID, :RECEIVER_ID, 'N', NULL)";
               cmd2.Parameters.Add(new OracleParameter("NOTE_ID", noteId));
               cmd2.Parameters.Add(new OracleParameter("RECEIVER_ID", receiverId));

               await cmd2.ExecuteNonQueryAsync();
           }

           return noteId;
       }
       */
        // 1. NOTE 본문 생성
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = @"
                    INSERT INTO NOTES (NOTE_ID, SENDER_ID, TITLE, CONTENT, KEY, SENT_AT)
                    VALUES (SEQ_NOTES.NEXTVAL, :P_SENDER_ID, :P_TITLE, :P_CONTENT, :P_KEY_IV, SYSDATE)
                    RETURNING NOTE_ID INTO :P_NOTE_ID";

            // IN 파라미터
            cmd.Parameters.Add("P_SENDER_ID", OracleDbType.Varchar2, 50).Value = note.SenderId;
            cmd.Parameters.Add("P_TITLE", OracleDbType.Varchar2, 200).Value = note.Title ?? string.Empty;

            // 1) 서버에서 AES 키/IV 생성 및 메시지 암호화
            var (cipherText, aesKey, iv) = CryptoHelper.EncryptWithNewKey(note.Content);

            // 2) 세션키+IV를 서버 RSA 공개키로 암호화
            RSAParameters serverPublicKey = _rsaKeyService.GetPublicKey();
            byte[] encryptedKeyIv = CryptoHelper.EncryptKeyAndIV(aesKey, iv, serverPublicKey);

            var base64KeyIv = Convert.ToBase64String(encryptedKeyIv);
            Console.WriteLine($"[Before insert] keyIv length={base64KeyIv.Length}");

            cmd.Parameters.Add("P_CONTENT", OracleDbType.Clob).Value = cipherText ?? string.Empty;
            cmd.Parameters.Add("P_KEY_IV", OracleDbType.Clob).Value = base64KeyIv;

            // OUT 파라미터
            var outParam = new OracleParameter("P_NOTE_ID", OracleDbType.Int64)
            {
                Direction = ParameterDirection.Output
            };
            cmd.Parameters.Add(outParam);

            await cmd.ExecuteNonQueryAsync();

            long noteId = long.Parse(outParam.Value.ToString());

            // 2. 수신자 저장 (다수)
            foreach (var receiverId in note.ReceiverIds)
            {
                using var cmd2 = conn.CreateCommand();
                cmd2.CommandText = @"
                        INSERT INTO NOTE_RECIPIENTS (NOTE_ID, RECEIVER_ID, IS_READ, READ_AT)
                        VALUES (:NOTE_ID, :RECEIVER_ID, 'N', NULL)";
                cmd2.Parameters.Add("NOTE_ID", OracleDbType.Int64).Value = noteId;
                cmd2.Parameters.Add("RECEIVER_ID", OracleDbType.Varchar2, 50).Value = receiverId;

                await cmd2.ExecuteNonQueryAsync();
            }

            return noteId;
        }
    }

    // 📌 첨부파일 등록 (SP_INSERT_NOTE_FILE)
    public async Task InsertNoteFileAsync(NoteFileDto file)
    {
        using var conn = new OracleConnection(_connStr);
        using var cmd = new OracleCommand("SP_INSERT_NOTE_FILE", conn);
        cmd.CommandType = CommandType.StoredProcedure;

        cmd.Parameters.Add("P_NOTE_ID", OracleDbType.Int64).Value = file.NoteId;
        cmd.Parameters.Add("P_UPLOADER_ID", OracleDbType.Varchar2).Value = file.UploaderId;
        cmd.Parameters.Add("P_FILE_NAME", OracleDbType.Varchar2).Value = file.FileName;
        cmd.Parameters.Add("P_FILE_PATH", OracleDbType.Varchar2).Value = file.FilePath;
        cmd.Parameters.Add("P_FILE_SIZE", OracleDbType.Int64).Value = file.FileSize;

        await conn.OpenAsync();
        await cmd.ExecuteNonQueryAsync();
    }

    // 📌 첨부파일 목록 조회 (SP_GET_NOTE_FILES)
    public async Task<List<NoteFileDto>> GetNoteFilesAsync(long noteId)
    {
        var list = new List<NoteFileDto>();
        using var conn = new OracleConnection(_connStr);
        using var cmd = new OracleCommand("SP_GET_NOTE_FILES", conn)
        {
            CommandType = CommandType.StoredProcedure
        };

        cmd.Parameters.Add("P_NOTE_ID", OracleDbType.Int64).Value = noteId;
        var cursor = cmd.Parameters.Add("P_CURSOR", OracleDbType.RefCursor);
        cursor.Direction = ParameterDirection.Output;

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new NoteFileDto
            {
                FileId = reader.GetString(0),
                NoteId = reader.GetInt64(1),
                UploaderId = reader.GetString(2),
                FileName = reader.GetString(3),
                FilePath = reader.GetString(4),
                FileSize = reader.IsDBNull(5) ? 0 : reader.GetInt64(5),
                UploadedAt = reader.GetDateTime(6)
            });
        }
        return list;
    }

    // 📌 단일 첨부파일 조회
    public async Task<NoteFileDto?> GetNoteFileAsync(string fileId)
    {
        using var conn = new OracleConnection(_connStr);
        using var cmd = new OracleCommand(
            "SELECT FILE_ID, NOTE_ID, UPLOADER_ID, FILE_NAME, FILE_PATH, FILE_SIZE, UPLOADED_AT " +
            "FROM NOTE_FILES WHERE FILE_ID = :FILE_ID", conn);

        cmd.Parameters.Add("FILE_ID", OracleDbType.Varchar2).Value = fileId;

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return new NoteFileDto
            {
                FileId = reader.GetString(0),
                NoteId = reader.GetInt64(1),
                UploaderId = reader.GetString(2),
                FileName = reader.GetString(3),
                FilePath = reader.GetString(4),
                FileSize = reader.IsDBNull(5) ? 0 : reader.GetInt64(5),
                UploadedAt = reader.GetDateTime(6)
            };
        }
        return null;
    }

    // 📌 쪽지 상세 조회 (SP_GET_NOTE_DETAIL)
    //public async Task<NoteDto?> GetNoteDetailAsync(long noteId)
    //{
    //    using var conn = new OracleConnection(_connStr);
    //    using var cmd = new OracleCommand("SP_GET_NOTE_DETAIL", conn)
    //    {
    //        CommandType = CommandType.StoredProcedure
    //    };

    //    cmd.Parameters.Add("P_NOTE_ID", OracleDbType.Int64).Value = noteId;
    //    var cursor = cmd.Parameters.Add("P_CURSOR", OracleDbType.RefCursor);
    //    cursor.Direction = ParameterDirection.Output;

    //    await conn.OpenAsync();
    //    using var reader = await cmd.ExecuteReaderAsync();
    //    if (await reader.ReadAsync())
    //    {
    //        return new NoteDto
    //        {
    //            Note_Id = reader.GetInt64(0),
    //            SenderId = reader.GetString(1),
    //            SenderName = reader.IsDBNull(2) ? "" : reader.GetString(2),
    //            ReceiverId = reader.GetString(3),
    //            ReceiverName = reader.IsDBNull(4) ? "" : reader.GetString(4),
    //            Title = reader.GetString(5),
    //            Content = reader.IsDBNull(6) ? "" : reader.GetString(6),
    //            SentAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
    //            IsRead = reader.GetString(8) == "Y"
    //        };
    //    }
    //    return null;
    //}
    public async Task<NoteDto?> GetNoteDetailAsync(long noteId)
    {
        var sql = @"
        SELECT 
               n.NOTE_ID,
               n.SENDER_ID,
               s.USER_NAME AS SENDER_NAME,
               r.RECEIVER_ID,
               ur.USER_NAME AS RECEIVER_NAME,
               n.TITLE,
               n.CONTENT,     -- CLOB
               n.SENT_AT,
               r.IS_READ,
               r.READ_AT,
               r.IS_FAVORITE, -- ⭐ 중요표시 여부
               r.FAVORITE_AT, -- ⭐ 중요표시 시각
               n.KEY          -- CLOB (암호키)
          FROM NOTES n
          JOIN NOTE_RECIPIENTS r 
            ON n.NOTE_ID = r.NOTE_ID
          LEFT JOIN USERS s 
            ON n.SENDER_ID = s.USER_ID
          LEFT JOIN USERS ur 
            ON r.RECEIVER_ID = ur.USER_ID
         WHERE n.NOTE_ID = :P_NOTE_ID";

        using var conn = new OracleConnection(_connStr);
        using var cmd = new OracleCommand(sql, conn);
        cmd.Parameters.Add("P_NOTE_ID", OracleDbType.Int64).Value = noteId;

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        if (await reader.ReadAsync())
        {
            try
            {
                // ✅ CLOB 컬럼 읽기
                string messageCipher = reader.IsDBNull(reader.GetOrdinal("CONTENT"))
                    ? "" : reader.GetString(reader.GetOrdinal("CONTENT"));

                string keyIvCipher = reader.IsDBNull(reader.GetOrdinal("KEY"))
                    ? "" : reader.GetString(reader.GetOrdinal("KEY"));

                Console.WriteLine($"DB values: messageCipher len={messageCipher?.Length}, keyIvCipher len={keyIvCipher?.Length}");

                // ✅ RSA 복호화
                var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                    Convert.FromBase64String(keyIvCipher),
                    _rsaKeyService.GetPrivateKey()
                );

                Console.WriteLine($"aesKey.Length={aesKey.Length}, iv.Length={iv.Length}");

                // ✅ AES 복호화
                string plainContent = CryptoHelper.DecryptMessage(messageCipher, aesKey, iv);

                return new NoteDto
                {
                    Note_Id = reader.GetInt64(0),
                    SenderId = reader.GetString(1),
                    SenderName = reader.IsDBNull(2) ? "시스템 전송" : reader.GetString(2),
                    ReceiverId = reader.GetString(3),
                    ReceiverName = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    Title = reader.GetString(5),
                    Content = plainContent,
                    SentAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
                    IsRead = reader.GetString(8) == "Y",
                    ReadAt = reader.IsDBNull(9) ? DateTime.MinValue : reader.GetDateTime(9),

                    // ⭐ 중요표시 컬럼 매핑
                    IsFavorite = !reader.IsDBNull(10) && reader.GetString(10) == "Y",
                    FavoriteAt = reader.IsDBNull(11) ? (DateTime?)null : reader.GetDateTime(11)
                };
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"복호화 실패: {ex.Message}");

                return new NoteDto
                {
                    Note_Id = reader.GetInt64(0),
                    SenderId = reader.GetString(1),
                    SenderName = reader.IsDBNull(2) ? "시스템 전송" : reader.GetString(2),
                    ReceiverId = reader.GetString(3),
                    ReceiverName = reader.IsDBNull(4) ? "" : reader.GetString(4),
                    Title = reader.GetString(5),
                    Content = "[복호화 실패]",
                    SentAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
                    IsRead = reader.GetString(8) == "Y",
                    ReadAt = reader.IsDBNull(9) ? DateTime.MinValue : reader.GetDateTime(9),

                    // ⭐ 복호화 실패시에도 중요표시 상태는 표시
                    IsFavorite = !reader.IsDBNull(10) && reader.GetString(10) == "Y",
                    FavoriteAt = reader.IsDBNull(11) ? (DateTime?)null : reader.GetDateTime(11)
                };
            }
        }

        return null;
    }



    // 📩 받은 쪽지 목록
    //public async Task<List<NoteDto>> GetReceivedNotesAsync(string userId)
    //{
    //var list = new List<NoteDto>();
    //using var conn = new OracleConnection(_connStr);
    //using var cmd = new OracleCommand("SP_GET_RECEIVED_NOTES", conn)
    //{
    //    CommandType = CommandType.StoredProcedure
    //};

    //cmd.Parameters.Add("P_USER_ID", OracleDbType.Varchar2).Value = userId;
    //var cursor = cmd.Parameters.Add("P_CURSOR", OracleDbType.RefCursor);
    //cursor.Direction = ParameterDirection.Output;

    //await conn.OpenAsync();
    //using var reader = await cmd.ExecuteReaderAsync();
    //while (await reader.ReadAsync())
    //{
    //    list.Add(new NoteDto
    //    {
    //        Note_Id = reader.GetInt64(0),                 // NOTE_ID
    //        SenderId = reader.GetString(1),                // SENDER_ID
    //        SenderName = reader.IsDBNull(2) ? "" : reader.GetString(2), // SENDER_NAME
    //        ReceiverId = reader.GetString(3),                // RECEIVER_ID
    //        Title = reader.GetString(4),                // TITLE
    //        Content = reader.IsDBNull(5) ? "" : reader.GetString(5), // CONTENT
    //        AttachmentPath = reader.IsDBNull(6) ? null : reader.GetString(6), // ATTACH_PATH
    //        SentAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
    //        IsRead = reader.GetString(8) == "Y"
    //    });
    //}
    //return list;
    /*var list = new List<NoteDto>();

    using var conn = new OracleConnection(_connStr);
    using var cmd = new OracleCommand("SP_GET_RECEIVED_NOTES", conn)
    {
        CommandType = CommandType.StoredProcedure
    };

    cmd.Parameters.Add("P_USER_ID", OracleDbType.Varchar2).Value = userId;
    var cursor = cmd.Parameters.Add("P_CURSOR", OracleDbType.RefCursor);
    cursor.Direction = ParameterDirection.Output;

    await conn.OpenAsync();
    using var reader = await cmd.ExecuteReaderAsync();

    while (await reader.ReadAsync())
    {
        try
        {
            // 1) DB에서 암호문과 Key/IV 읽기
            string cipherText = reader.IsDBNull(5) ? "" : reader.GetString(5); // CONTENT
            string keyIvCipher = reader.IsDBNull(8) ? "" : reader.GetString(8); // KEY (RSA 암호문)

            string plainContent = "";

            if (!string.IsNullOrEmpty(cipherText) && !string.IsNullOrEmpty(keyIvCipher))
            {
                // 2) RSA 개인키로 AES Key/IV 복호화
                var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                    Convert.FromBase64String(keyIvCipher),
                    _rsaKeyService.GetPrivateKey()
                );

                // 3) AES 복호화
                plainContent = CryptoHelper.DecryptMessage(cipherText, aesKey, iv);
            }

            // 4) NoteDto 매핑
            list.Add(new NoteDto
            {
                Note_Id = reader.GetInt64(0),                  // NOTE_ID
                SenderId = reader.GetString(1),                 // SENDER_ID
                SenderName = reader.IsDBNull(2) ? "" : reader.GetString(2), // SENDER_NAME
                ReceiverId = reader.GetString(3),                 // RECEIVER_ID
                Title = reader.GetString(4),                 // TITLE
                Content = plainContent,                        // ✅ 복호화된 평문
                AttachmentPath = reader.IsDBNull(6) ? null : reader.GetString(6), // FILE_PATH
                SentAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7), // SENT_AT
                IsRead = reader.GetString(9) == "Y"           // IS_READ
            });
        }
        catch
        {
            // 복호화 실패 시 fallback
            list.Add(new NoteDto
            {
                Note_Id = reader.GetInt64(0),
                SenderId = reader.GetString(1),
                SenderName = reader.IsDBNull(2) ? "" : reader.GetString(2),
                ReceiverId = reader.GetString(3),
                Title = reader.GetString(4),
                Content = "[복호화 실패]",
                AttachmentPath = reader.IsDBNull(6) ? null : reader.GetString(6),
                SentAt = reader.IsDBNull(7) ? DateTime.MinValue : reader.GetDateTime(7),
                IsRead = reader.GetString(9) == "Y"
            });
        }
    }

    return list;
}*/
    public async Task<List<NoteDto>> GetReceivedNotesAsync(string userId, int page = 0, int limit = 10)
    {
        using var conn = new OracleConnection(_connStr);

        var sql = @"
        SELECT *
            FROM (
                SELECT t.*, ROWNUM AS rnum
                FROM (
                    SELECT 
                        n.NOTE_ID,                        -- 쪽지 ID
                        n.SENDER_ID,                      -- 보낸 사람 ID
                        s.USER_NAME AS SENDER_NAME,       -- 보낸 사람 이름
                        r.RECEIVER_ID,                    -- 수신자 ID
                        n.TITLE,                          -- 제목
                        n.CONTENT,                        -- 내용
                        n.SENT_AT,                        -- 보낸 시각
                        n.KEY,                            -- 암호화 키
                        r.IS_READ,                        -- 읽음 여부
                        r.IS_FAVORITE,                    -- 즐겨찾기 여부
                        r.FAVORITE_AT,                    -- 즐겨찾기 표시 시각

                        -- ✅ 첨부파일 존재 여부
                        CASE 
                            WHEN EXISTS (
                                SELECT 1 
                                  FROM CHATDB.NOTE_FILES f2
                                 WHERE f2.NOTE_ID = n.NOTE_ID
                            ) THEN 'Y'
                            ELSE 'N'
                        END AS HAS_FILE

                    FROM CHATDB.NOTES n
                    JOIN CHATDB.NOTE_RECIPIENTS r ON n.NOTE_ID = r.NOTE_ID
                    LEFT JOIN CHATDB.USERS s ON n.SENDER_ID = s.USER_ID
                    WHERE r.RECEIVER_ID = :userId
                    ORDER BY n.SENT_AT DESC   -- ✅ 내부 ORDER BY 유지
                ) t
                WHERE ROWNUM <= (:page + 1) * :limit   -- 상한
            )
            WHERE rnum > (:page * :limit)              -- 하한
            ORDER BY SENT_AT DESC                     -- ✅ 외부에서도 정렬 보장
            ";

        var result = await conn.QueryAsync<NoteRaw>(sql, new
        {
            userId,
            page,
            limit
        });

        var list = new List<NoteDto>();

        foreach (var row in result)
        {
            try
            {
                string plainContent = "";

                if (!string.IsNullOrEmpty(row.CONTENT) && !string.IsNullOrEmpty(row.KEY))
                {
                    var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                        Convert.FromBase64String(row.KEY),
                        _rsaKeyService.GetPrivateKey()
                    );

                    plainContent = CryptoHelper.DecryptMessage(row.CONTENT, aesKey, iv);
                }

                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "시스템 전송",
                    ReceiverId = row.RECEIVER_ID,
                    Title = row.TITLE,
                    Content = plainContent,
                    //AttachmentPath = row.ATTACH_PATH,
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    IsRead = row.IS_READ == "Y",
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    // ⭐ 중요표시 컬럼 매핑
                    IsFavorite = row.IS_FAVORITE == "Y",
                    FavoriteAt = row.FAVORITE_AT
                });
            }
            catch
            {
                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "시스템 전송",
                    ReceiverId = row.RECEIVER_ID,
                    Title = row.TITLE,
                    Content = "[복호화 실패]",
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    IsRead = row.IS_READ == "Y",
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    // ⭐ 복호화 실패 시에도 별 상태 유지
                    IsFavorite = row.IS_FAVORITE == "Y",
                    FavoriteAt = row.FAVORITE_AT
                });
            }
        }

        return list;
    }

    public async Task<List<NoteDto>> GetReceivedCriteriaNotesAsync(SearchCriteria searchCriteria)
    {
        using var conn = new OracleConnection(_connStr);

        var sql = @"
        SELECT 
                n.NOTE_ID,                      -- 쪽지 ID
                n.SENDER_ID,                    -- 보낸 사람 ID
                s.USER_NAME AS SENDER_NAME,     -- 보낸 사람 이름
                r.RECEIVER_ID,                  -- 받은 사람 ID
                n.TITLE,                        -- 제목
                n.CONTENT,                      -- 내용
                n.SENT_AT,                      -- 보낸 시각
                n.KEY,                          -- 암호화 키
                r.IS_READ,                      -- 읽음 여부
                r.IS_FAVORITE,                  -- 즐겨찾기 여부
                r.FAVORITE_AT,                  -- 즐겨찾기 표시 시각

                -- ✅ 첨부파일 존재 여부 ('Y' or 'N')
                CASE 
                    WHEN EXISTS (
                        SELECT 1 
                          FROM CHATDB.NOTE_FILES f 
                         WHERE f.NOTE_ID = n.NOTE_ID
                    ) THEN 'Y'
                    ELSE 'N'
                END AS HAS_FILE

            FROM CHATDB.NOTES n
            JOIN CHATDB.NOTE_RECIPIENTS r ON n.NOTE_ID = r.NOTE_ID
            LEFT JOIN CHATDB.USERS s ON n.SENDER_ID = s.USER_ID
            WHERE r.RECEIVER_ID = :UserId
              AND (:FavoriteOnly = 0 OR r.IS_FAVORITE = 'Y')
            ORDER BY n.SENT_AT DESC
            ";

        var result = await conn.QueryAsync<NoteRaw>(sql, new
        {
            searchCriteria.UserId,
            FavoriteOnly = searchCriteria.FavoriteOnly ? 1 : 0
        });

        string keyword = searchCriteria.Keyword?.Trim() ?? "";
        IEnumerable<NoteRaw> filtered = result;

        switch (searchCriteria.Type)
        {
            case "1": // 제목
                filtered = result.Where(n =>
                    !string.IsNullOrEmpty(n.TITLE) &&
                    n.TITLE.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                break;

            case "2": // 내용
                filtered = result.Where(n =>
                {
                    try
                    {
                        string plainContent = "";

                        if (!string.IsNullOrEmpty(n.CONTENT) && !string.IsNullOrEmpty(n.KEY))
                        {
                            var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                                Convert.FromBase64String(n.KEY),
                                _rsaKeyService.GetPrivateKey());
                            plainContent = CryptoHelper.DecryptMessage(n.CONTENT, aesKey, iv);
                        }

                        return plainContent.Contains(keyword, StringComparison.OrdinalIgnoreCase);
                    }
                    catch { return false; }
                });
                break;

            case "3": // 보낸 사람
                filtered = result.Where(n =>
                    !string.IsNullOrEmpty(n.SENDER_NAME) &&
                    n.SENDER_NAME.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                break;
        }

        var list = new List<NoteDto>();

        foreach (var row in filtered)
        {
            try
            {
                string plainContent = "";
                if (!string.IsNullOrEmpty(row.CONTENT) && !string.IsNullOrEmpty(row.KEY))
                {
                    var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                        Convert.FromBase64String(row.KEY),
                        _rsaKeyService.GetPrivateKey());
                    plainContent = CryptoHelper.DecryptMessage(row.CONTENT, aesKey, iv);
                }

                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "시스템 전송",
                    ReceiverId = row.RECEIVER_ID,
                    Title = row.TITLE,
                    Content = plainContent,
                    //AttachmentPath = row.ATTACH_PATH,
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    IsRead = row.IS_READ == "Y",
                    IsFavorite = row.IS_FAVORITE == "Y",
                    FavoriteAt = row.FAVORITE_AT
                });
            }
            catch
            {
                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "시스템 전송",
                    ReceiverId = row.RECEIVER_ID,
                    Title = row.TITLE,
                    Content = "[복호화 실패]",
                    //AttachmentPath = row.ATTACH_PATH,
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    IsRead = row.IS_READ == "Y",
                    IsFavorite = row.IS_FAVORITE == "Y",
                    FavoriteAt = row.FAVORITE_AT
                });
            }
        }

        return list;
    }


    // 📤 보낸 쪽지 목록
    //public async Task<List<NoteDto>> GetSentNotesAsync(string userId, string userName, int page = 0, int limit = 10)
    //{
    //    using var conn = new OracleConnection(_connStr);

    //    var list = new List<NoteDto>();

    //    var sql = @"
    //        SELECT * FROM (
    //            SELECT t.*, ROWNUM rnum
    //            FROM (
    //                SELECT n.NOTE_ID,                     -- 쪽지 ID
    //                        n.SENDER_ID,                   -- 보낸 사람 ID
    //                        :userName AS SENDER_NAME,      -- 보낸 사람 이름 (로그인 유저명)
    //                        n.TITLE,                       -- 제목
    //                        n.SENT_AT,                     -- 보낸 시각
    //                        (SELECT nn.CONTENT FROM CHATDB.NOTES nn WHERE nn.NOTE_ID = n.NOTE_ID) AS CONTENT,
    //                        (SELECT nn.KEY FROM CHATDB.NOTES nn WHERE nn.NOTE_ID = n.NOTE_ID) AS KEY,
    //                        CASE 
    //                            WHEN COUNT(r.RECEIVER_ID) = 1 
    //                                THEN MAX(u.USER_NAME)  -- 수신자 1명
    //                            ELSE MAX(u.USER_NAME) || ' 외 ' || (COUNT(r.RECEIVER_ID) - 1) || '명'
    //                        END AS RECEIVER_NAMES,         -- 수신자 표시
    //                        CASE 
    //                            WHEN COUNT(f.FILE_ID) > 0 THEN 'Y'
    //                            ELSE 'N'
    //                        END AS HAS_FILE                -- 첨부파일 여부
    //                FROM CHATDB.NOTES n
    //                JOIN CHATDB.NOTE_RECIPIENTS r ON n.NOTE_ID = r.NOTE_ID
    //                LEFT JOIN CHATDB.USERS u ON r.RECEIVER_ID = u.USER_ID
    //                LEFT JOIN CHATDB.NOTE_FILES f ON n.NOTE_ID = f.NOTE_ID
    //                WHERE n.SENDER_ID = :userId
    //                GROUP BY n.NOTE_ID, n.SENDER_ID, n.TITLE, n.SENT_AT
    //                ORDER BY n.SENT_AT DESC
    //            ) t
    //            WHERE ROWNUM <= (:page + 1) * :limit
    //        )
    //        WHERE rnum > (:page * :limit)";


    //    var result = await conn.QueryAsync<NoteRaw>(sql, new
    //    {
    //        userId,
    //        userName,
    //        page,
    //        limit
    //    });

    //    foreach (var row in result)
    //    {
    //        try
    //        {
    //            string plainContent = "";

    //            if (!string.IsNullOrEmpty(row.CONTENT) && !string.IsNullOrEmpty(row.KEY))
    //            {
    //                var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
    //                    Convert.FromBase64String(row.KEY),
    //                    _rsaKeyService.GetPrivateKey()
    //                );
    //                plainContent = CryptoHelper.DecryptMessage(row.CONTENT, aesKey, iv);
    //            }

    //            list.Add(new NoteDto
    //            {
    //                Note_Id = row.NOTE_ID,
    //                SenderId = row.SENDER_ID,
    //                SenderName = row.SENDER_NAME ?? "시스템 전송",
    //                ReceiverId = row.RECEIVER_ID,
    //                ReceiverName = row.RECEIVER_NAMES,
    //                Title = row.TITLE,
    //                Content = plainContent,
    //                AttachmentPath = row.ATTACH_PATH,
    //                SentAt = row.SENT_AT ?? DateTime.MinValue,
    //                IsRead = row.IS_READ == "Y"
    //            });
    //        }
    //        catch
    //        {
    //            list.Add(new NoteDto
    //            {
    //                Note_Id = row.NOTE_ID,
    //                SenderId = row.SENDER_ID,
    //                SenderName = row.SENDER_NAME ?? "시스템 전송",
    //                ReceiverId = row.RECEIVER_ID,
    //                ReceiverName = row.RECEIVER_NAMES,
    //                Title = row.TITLE,
    //                Content = "[복호화 실패]",
    //                AttachmentPath = row.ATTACH_PATH,
    //                SentAt = row.SENT_AT ?? DateTime.MinValue,
    //                IsRead = row.IS_READ == "Y"
    //            });
    //        }
    //    }
    //    return list;
    //}

    public async Task<List<NoteDto>> GetSentNotesAsync(string userId, string userName, int page = 0, int limit = 10)
    {
        using var conn = new OracleConnection(_connStr);
        var list = new List<NoteDto>();

        var sql = @"
        SELECT *
            FROM (
                SELECT t.*, ROWNUM AS rnum
                FROM (
                    SELECT 
                        n.NOTE_ID,                           -- 쪽지 ID
                        n.SENDER_ID,                         -- 보낸 사람 ID
                        :userName AS SENDER_NAME,            -- 로그인 사용자명
                        n.TITLE,                             -- 제목
                        n.SENT_AT,                           -- 보낸 시각
                        n.SENDER_FAVORITE,                   -- ⭐ 발신자 즐겨찾기 여부
                        n.SENDER_FAVORITE_AT,                -- ⭐ 표시 시각

                        -- ✅ CLOB 안전하게 스칼라 서브쿼리로 조회
                        (SELECT nn.CONTENT FROM CHATDB.NOTES nn WHERE nn.NOTE_ID = n.NOTE_ID) AS CONTENT,
                        (SELECT nn.KEY     FROM CHATDB.NOTES nn WHERE nn.NOTE_ID = n.NOTE_ID) AS KEY,

                        -- ✅ 수신자 표시 (대표 + 외 몇 명)
                        CASE 
                            WHEN COUNT(DISTINCT r.RECEIVER_ID) = 1 THEN 
                                MAX(u.USER_NAME)
                            ELSE 
                                MAX(u.USER_NAME) || ' 외 ' || (COUNT(DISTINCT r.RECEIVER_ID) - 1) || '명'
                        END AS RECEIVER_NAMES,

                        -- ✅ 첨부파일 여부
                        CASE 
                            WHEN EXISTS (
                                SELECT 1 FROM CHATDB.NOTE_FILES f2
                                 WHERE f2.NOTE_ID = n.NOTE_ID
                            ) THEN 'Y'
                            ELSE 'N'
                        END AS HAS_FILE

                    FROM CHATDB.NOTES n
                    JOIN CHATDB.NOTE_RECIPIENTS r ON n.NOTE_ID = r.NOTE_ID
                    LEFT JOIN CHATDB.USERS u ON r.RECEIVER_ID = u.USER_ID
                    WHERE n.SENDER_ID = :userId
                    GROUP BY n.NOTE_ID, n.SENDER_ID, n.TITLE, n.SENT_AT, 
                             n.SENDER_FAVORITE, n.SENDER_FAVORITE_AT
                    ORDER BY n.SENT_AT DESC
                ) t
                WHERE ROWNUM <= (:page + 1) * :limit
            )
            WHERE rnum > (:page * :limit)
            ORDER BY SENT_AT DESC
            ";

        var result = await conn.QueryAsync<NoteRaw>(sql, new
        {
            userId,
            userName,
            page,
            limit
        });

        foreach (var row in result)
        {
            try
            {
                string plainContent = "";

                if (!string.IsNullOrEmpty(row.CONTENT) && !string.IsNullOrEmpty(row.KEY))
                {
                    var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                        Convert.FromBase64String(row.KEY),
                        _rsaKeyService.GetPrivateKey()
                    );
                    plainContent = CryptoHelper.DecryptMessage(row.CONTENT, aesKey, iv);
                }

                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "시스템 전송",
                    ReceiverName = row.RECEIVER_NAMES,
                    Title = row.TITLE,
                    Content = plainContent,
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,

                    // ⭐ 발신자 즐겨찾기 매핑
                    IsSenderFavorite = row.SENDER_FAVORITE == "Y"
                });
            }
            catch
            {
                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "시스템 전송",
                    ReceiverName = row.RECEIVER_NAMES,
                    Title = row.TITLE,
                    Content = "[복호화 실패]",
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    IsSenderFavorite = row.SENDER_FAVORITE == "Y"
                });
            }
        }

        return list;
    }

    public async Task<List<NoteDto>> GetSentCriteriaNotesAsync(SearchCriteria searchCriteria)
    {
        using var conn = new OracleConnection(_connStr);

        var sql = @"
        SELECT 
            n.NOTE_ID,                              -- 쪽지 ID
            n.SENDER_ID,                            -- 보낸 사람 ID
            :userName AS SENDER_NAME,               -- 로그인 사용자명
            n.TITLE,                                -- 제목
            n.SENT_AT,                              -- 보낸 시각
            n.SENDER_FAVORITE,                      -- ⭐ 발신자 즐겨찾기 여부
            n.SENDER_FAVORITE_AT,                   -- ⭐ 표시 시각

            -- ✅ CLOB 안전하게 개별 조회
            (SELECT nn.CONTENT FROM CHATDB.NOTES nn WHERE nn.NOTE_ID = n.NOTE_ID) AS CONTENT,
            (SELECT nn.KEY     FROM CHATDB.NOTES nn WHERE nn.NOTE_ID = n.NOTE_ID) AS KEY,

            CASE 
                WHEN COUNT(DISTINCT r.RECEIVER_ID) = 1 THEN 
                    MAX(u.USER_NAME)
                ELSE 
                    MAX(u.USER_NAME) || ' 외 ' || (COUNT(DISTINCT r.RECEIVER_ID) - 1) || '명'
            END AS RECEIVER_NAMES,

            LISTAGG(u.USER_NAME, ', ') 
                WITHIN GROUP (ORDER BY u.USER_NAME) AS RECEIVER_NAMES2,

            CASE 
                WHEN EXISTS (
                    SELECT 1 FROM CHATDB.NOTE_FILES f2
                     WHERE f2.NOTE_ID = n.NOTE_ID
                ) THEN 'Y'
                ELSE 'N'
            END AS HAS_FILE

        FROM CHATDB.NOTES n
        JOIN CHATDB.NOTE_RECIPIENTS r ON n.NOTE_ID = r.NOTE_ID
        LEFT JOIN CHATDB.USERS u ON r.RECEIVER_ID = u.USER_ID
        WHERE n.SENDER_ID = :userId
          AND (:FavoriteOnly = 0 OR n.SENDER_FAVORITE = 'Y')
        GROUP BY 
            n.NOTE_ID, n.SENDER_ID, n.TITLE, n.SENT_AT, 
            n.SENDER_FAVORITE, n.SENDER_FAVORITE_AT
        ORDER BY n.SENT_AT DESC
        ";

        var result = await conn.QueryAsync<NoteRaw>(sql, new
        {
            searchCriteria.UserId,
            searchCriteria.UserName,
            FavoriteOnly = searchCriteria.FavoriteOnly ? 1 : 0
        });

        // 🔍 2️. 검색 조건 필터링
        string keyword = searchCriteria.Keyword?.Trim() ?? "";
        IEnumerable<NoteRaw> filtered = result;

        switch (searchCriteria.Type)
        {
            case "1": // 제목 검색
                filtered = result.Where(n =>
                    !string.IsNullOrEmpty(n.TITLE) &&
                    n.TITLE.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                break;

            case "2": // 내용 검색 (AES 복호화)
                filtered = result.Where(n =>
                {
                    try
                    {
                        if (string.IsNullOrEmpty(n.CONTENT) || string.IsNullOrEmpty(n.KEY))
                            return false;

                        var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                            Convert.FromBase64String(n.KEY),
                            _rsaKeyService.GetPrivateKey());
                        string plain = CryptoHelper.DecryptMessage(n.CONTENT, aesKey, iv);

                        return plain.Contains(keyword, StringComparison.OrdinalIgnoreCase);
                    }
                    catch
                    {
                        return false; // 복호화 실패 → 검색 제외
                    }
                });
                break;

            case "3": // 수신자명 검색
                filtered = result.Where(n =>
                    !string.IsNullOrEmpty(n.RECEIVER_NAMES2) &&
                    n.RECEIVER_NAMES2.Contains(keyword, StringComparison.OrdinalIgnoreCase));
                break;
        }

        // 🔁 3️. 결과 매핑
        var list = new List<NoteDto>();

        foreach (var row in filtered)
        {
            try
            {
                string plainContent = "";

                if (!string.IsNullOrEmpty(row.CONTENT) && !string.IsNullOrEmpty(row.KEY))
                {
                    var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                        Convert.FromBase64String(row.KEY),
                        _rsaKeyService.GetPrivateKey());
                    plainContent = CryptoHelper.DecryptMessage(row.CONTENT, aesKey, iv);
                }

                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "",
                    ReceiverName = row.RECEIVER_NAMES,
                    Title = row.TITLE,
                    Content = plainContent,
                    SentAt = row.SENT_AT ?? DateTime.MinValue,

                    // 📎 첨부파일 여부
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    // ⭐ 발신자 즐겨찾기 상태
                    IsSenderFavorite = row.SENDER_FAVORITE == "Y",
                    SenderFavoriteAt = row.SENDER_FAVORITE_AT
                });
            }
            catch
            {
                list.Add(new NoteDto
                {
                    Note_Id = row.NOTE_ID,
                    SenderId = row.SENDER_ID,
                    SenderName = row.SENDER_NAME ?? "",
                    ReceiverName = row.RECEIVER_NAMES,
                    Title = row.TITLE,
                    Content = "[복호화 실패]",
                    SentAt = row.SENT_AT ?? DateTime.MinValue,
                    HasAttachment = row.HAS_FILE == "Y",
                    AttachmentPath = (row.HAS_FILE == "Y") ? "file" : string.Empty,
                    IsSenderFavorite = row.SENDER_FAVORITE == "Y"
                });
            }
        }

        return list;
    }

    private async Task MarkNoteAsReadAsync(long noteId, string receiverId)
    {
        /* using var conn = new OracleConnection(_connStr);
         using var cmd = new OracleCommand("SP_MARK_NOTE_AS_READ", conn)
         {
             CommandType = CommandType.StoredProcedure
         };

         cmd.Parameters.Add("P_NOTE_ID", OracleDbType.Int64).Value = noteId;
         cmd.Parameters.Add("P_RECEIVER_ID", OracleDbType.Varchar2).Value = receiverId;

         await conn.OpenAsync();
         await cmd.ExecuteNonQueryAsync();*/

        using var conn = new OracleConnection(_connStr);
        using var cmd = conn.CreateCommand();
        cmd.CommandType = CommandType.Text;

        cmd.CommandText = @"
        UPDATE NOTE_RECIPIENTS
           SET IS_READ = 'Y',
               READ_AT = SYSDATE
         WHERE NOTE_ID = :NOTE_ID
           AND RECEIVER_ID = :RECEIVER_ID
           AND IS_READ = 'N'";  // 이미 읽은 건 중복 UPDATE 방지

        cmd.Parameters.Add(new OracleParameter("NOTE_ID", OracleDbType.Int64) { Value = noteId });
        cmd.Parameters.Add(new OracleParameter("RECEIVER_ID", OracleDbType.Varchar2) { Value = receiverId });

        await conn.OpenAsync();
        await cmd.ExecuteNonQueryAsync();
    }

    //public async Task<List<NoteRecipientDto>> GetNoteRecipientsAsync(long noteId)
    //{
    //    var list = new List<NoteRecipientDto>();

    //    using var conn = new OracleConnection(_connStr);
    //    using var cmd = new OracleCommand(@"
    //    SELECT r.RECEIVER_ID,
    //           u.USER_NAME,
    //           r.IS_READ,
    //           r.READ_AT
    //      FROM NOTE_RECIPIENTS r
    //      JOIN USERS u ON r.RECEIVER_ID = u.USER_ID
    //     WHERE r.NOTE_ID = :NOTE_ID", conn);

    //    cmd.Parameters.Add("NOTE_ID", OracleDbType.Int64).Value = noteId;

    //    await conn.OpenAsync();
    //    using var reader = await cmd.ExecuteReaderAsync();
    //    while (await reader.ReadAsync())
    //    {
    //        list.Add(new NoteRecipientDto
    //        {
    //            ReceiverId = reader.GetString(0),
    //            ReceiverName = reader.GetString(1),
    //            IsRead = reader.GetString(2) == "Y",
    //            ReadAt = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3)
    //        });
    //    }

    //    return list;
    //}

    public async Task<List<NoteRecipientDto>> GetNoteRecipientsAsync(long noteId)
    {
        var list = new List<NoteRecipientDto>();

        using var conn = new OracleConnection(_connStr);
        using var cmd = new OracleCommand(@"
        SELECT 
            r.RECEIVER_ID,
            u.USER_NAME,
            r.IS_READ,
            r.READ_AT,
            r.IS_FAVORITE,
            r.FAVORITE_AT
        FROM NOTE_RECIPIENTS r
        JOIN USERS u ON r.RECEIVER_ID = u.USER_ID
        WHERE r.NOTE_ID = :NOTE_ID", conn);

        cmd.Parameters.Add("NOTE_ID", OracleDbType.Int64).Value = noteId;

        await conn.OpenAsync();
        using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            var dto = new NoteRecipientDto
            {
                ReceiverId = reader.GetString(0),
                ReceiverName = reader.GetString(1),
                IsRead = reader.GetString(2) == "Y",
                ReadAt = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3),

                // ⭐ 추가: 중요표시 정보
                IsFavorite = !reader.IsDBNull(4) && reader.GetString(4) == "Y",
                FavoriteAt = reader.IsDBNull(5) ? (DateTime?)null : reader.GetDateTime(5)
            };

            list.Add(dto);
        }

        return list;
    }

    public async Task UpdateFavoriteAsync(long noteId, string receiverId, bool isFavorite)
    {
        const string sql = @"
        UPDATE NOTE_RECIPIENTS
           SET IS_FAVORITE = :IS_FAVORITE,
               FAVORITE_AT = CASE WHEN :IS_FAVORITE = 'Y' THEN SYSDATE ELSE NULL END
         WHERE NOTE_ID = :NOTE_ID
           AND RECEIVER_ID = :RECEIVER_ID";

        using var conn = new OracleConnection(_connStr);
        await conn.ExecuteAsync(sql, new
        {
            NOTE_ID = noteId,
            RECEIVER_ID = receiverId,
            IS_FAVORITE = isFavorite ? "Y" : "N"
        });
    }

    public async Task UpdateSentFavoriteAsync(long noteId, bool isFavorite)
    {
        const string sql = @"
        UPDATE NOTES
           SET SENDER_FAVORITE = :IS_FAVORITE,
               SENDER_FAVORITE_AT = CASE WHEN :IS_FAVORITE = 'Y' THEN SYSDATE ELSE NULL END
         WHERE NOTE_ID = :NOTE_ID";

        using var conn = new OracleConnection(_connStr);
        await conn.ExecuteAsync(sql, new
        {
            NOTE_ID = noteId,
            IS_FAVORITE = isFavorite ? "Y" : "N"
        });
    }

    // 📌 쪽지 상세 + 첨부파일 목록
    public async Task<(NoteDto? Note, List<NoteFileDto> Files)> GetNoteWithFilesAsync(long noteId, string flg, string userId)
    {
        // 1. 쪽지 상세 조회 (한건만 취득)
        var note = await GetNoteDetailAsync(noteId);
        if (note == null)
            return (null, new List<NoteFileDto>());

        // 2. 읽음 처리 (받은 쪽지일 경우)
        if (flg.Equals("receive"))
        {
            await MarkNoteAsReadAsync(noteId, userId);
        }// 3. 보낸 쪽지일 경우 → 수신자 목록 모아서 표시
        else if (flg.Equals("sent", StringComparison.OrdinalIgnoreCase))
        {
            var receivers = new List<string>();

            using var conn = new OracleConnection(_connStr);
            using var cmd = new OracleCommand(@"
            SELECT u.USER_NAME
              FROM NOTE_RECIPIENTS r
              JOIN USERS u ON r.RECEIVER_ID = u.USER_ID
             WHERE r.NOTE_ID = :NOTE_ID", conn);

            cmd.Parameters.Add("NOTE_ID", OracleDbType.Int64).Value = noteId;

            await conn.OpenAsync();
            using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                receivers.Add(reader.GetString(0));
            }

            note.ReceiverName = string.Join(", ", receivers);
        }
        // 3. 첨부파일 목록 조회
        var files = await GetNoteFilesAsync(noteId);

        return (note, files);
    }

    public async Task<List<NoteSysDto>> GetUnreadMessagesForPollingAsync()
    {
        using var conn = new OracleConnection(_connStr);
        await conn.OpenAsync();
        using var tran = conn.BeginTransaction();

        try
        {
            // 1) 아직 전송되지 않은 시스템 쪽지 조회
            const string selectSql = @"
            SELECT 
                NOTESYS_ID AS NoteSysId,
                RECEIVE_ID AS ReceiveId,
                TITLE AS Title,
                CONTENT AS Content,
                IS_SEND AS IsSend
            FROM NOTES_SYS
            WHERE IS_SEND = 'N'
            FOR UPDATE SKIP LOCKED";

            var sysNotes = (await conn.QueryAsync<NoteSysDto>(
                    selectSql,
                    transaction: tran
                )).ToList();

            if (sysNotes.Count == 0)
            {
                tran.Commit();
                return sysNotes;
            }

            var results = new List<NoteSysDto>();

            // 🔥 INSERT NOTES + NOTE_RECIPIENTS
            foreach (var item in sysNotes)
            {
                // ========== INSERT NOTES ==========
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tran;
                cmd.BindByName = true;

                cmd.CommandText = @"
                INSERT INTO NOTES 
                    (NOTE_ID, SENDER_ID, TITLE, CONTENT, KEY_IV, SENT_AT)
                VALUES 
                    (SEQ_NOTES.NEXTVAL, :P_SENDER_ID, :P_TITLE, :P_CONTENT, :P_KEY_IV, SYSDATE)
                RETURNING NOTE_ID INTO :P_NOTE_ID";

                cmd.Parameters.Clear();

                cmd.Parameters.Add("P_SENDER_ID", OracleDbType.Varchar2, 50).Value = "SYSTEM";
                cmd.Parameters.Add("P_TITLE", OracleDbType.Varchar2, 200).Value = item.Title ?? "";

                // 1) 콘텐츠 AES 암호화
                var (cipherText, aesKey, iv) = CryptoHelper.EncryptWithNewKey(item.Content);

                // 2) AES Key+IV RSA로 암호화
                RSAParameters serverPublicKey = _rsaKeyService.GetPublicKey();
                byte[] encryptedKeyIv = CryptoHelper.EncryptKeyAndIV(aesKey, iv, serverPublicKey);
                string base64KeyIv = Convert.ToBase64String(encryptedKeyIv);

                cmd.Parameters.Add("P_CONTENT", OracleDbType.Clob).Value = cipherText;
                cmd.Parameters.Add("P_KEY_IV", OracleDbType.Clob).Value = base64KeyIv;

                var outNoteId = new OracleParameter("P_NOTE_ID", OracleDbType.Int64)
                {
                    Direction = ParameterDirection.Output
                };
                cmd.Parameters.Add(outNoteId);

                await cmd.ExecuteNonQueryAsync();

                long createdNoteId = Convert.ToInt64(outNoteId.Value);

                // ========== INSERT NOTE_RECIPIENTS ==========
                using var cmd2 = conn.CreateCommand();
                cmd2.Transaction = tran;
                cmd2.BindByName = true;

                cmd2.CommandText = @"
                INSERT INTO NOTE_RECIPIENTS 
                    (NOTE_ID, RECEIVER_ID, IS_READ, READ_AT)
                VALUES 
                    (:NOTE_ID, :RECEIVER_ID, 'N', NULL)";

                cmd2.Parameters.Add("NOTE_ID", OracleDbType.Int64).Value = createdNoteId;
                cmd2.Parameters.Add("RECEIVER_ID", OracleDbType.Varchar2, 50).Value = item.ReceiverId;

                await cmd2.ExecuteNonQueryAsync();

                results.Add(new NoteSysDto
                {   
                    NoteId = createdNoteId,
                    ReceiverId = item.ReceiverId
                });
            }

            // ========== 3) NOTES_SYS 전송 완료 처리 ==========
            const string updateSql = @"
            UPDATE NOTES_SYS
               SET IS_SEND = 'Y'
             WHERE NOTESYS_ID IN :Ids";

            var ids = sysNotes.Select(x => x.NoteSysId).ToArray();

            await conn.ExecuteAsync(updateSql, new { Ids = ids }, tran);

            tran.Commit();
            return results;
        }
        catch (Exception ex)
        {
            tran.Rollback();
            Console.WriteLine($"[ERROR] GetUnreadMessagesForPollingAsync FAILED: {ex}");
            throw;
        }
    }
}
