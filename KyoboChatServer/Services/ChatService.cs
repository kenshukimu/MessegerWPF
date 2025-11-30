/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : ChatService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 실시간 채팅(Chat) 기능의 핵심 비즈니스 로직을 처리하는 서비스 클래스
 *  - 주요 기능:
 *      ① 채팅방 생성 및 조회 (Stored Procedure 기반)
 *      ② 채팅방 참가자 관리
 *      ③ 메시지 암호화(AES+RSA) 저장 및 복호화 조회
 *      ④ 메시지 읽음 처리 / 채팅방 나가기 / 방 자동삭제
 * 
 * Security :
 *  - AES-256 (CBC + PKCS7) 메시지 암호화
 *  - RSA 공개키/개인키로 AES 키/IV 하이브리드 암호화
 *  - 서버단에서만 복호화 가능 (RSA Private Key 보유)
 * 
 * Dependencies :
 *  - OracleDapperContext : Oracle Connection 관리
 *  - RsaKeyService       : RSA 키 관리 (PEM 기반)
 *  - CryptoHelper        : AES/RSA 암복호화 유틸리티
 *  - OracleDynamicParameters : Oracle용 Dapper 파라미터 헬퍼
 * 
 * Used by :
 *  - ChatController
 *  - ChatHub (SignalR 실시간 이벤트)
 * 
 * Database :
 *  - 주요 Stored Procedures:
 *      SP_CREATE_OR_GET_CHAT_ROOM
 *      SP_GET_ROOM_PARTICIPANTS
 *      SP_GET_USER_ROOMS
 *      SP_MARK_MESSAGE_READ
 *****************************************************************************************/

using Dapper;
using Dapper.Oracle;
using KyoboChat.Shared.Dtos;
using KyoboChatClient.Helper;
using KyoboChatServer.Data;
using KyoboChatServer.Models;
using Oracle.ManagedDataAccess.Client;
using System.Data;
using System.Security.Cryptography;
using System.Threading;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// 💬 ChatService
    /// - 채팅방 생성, 참가자 관리, 메시지 암호화 저장/복호화 조회 등
    ///   채팅의 주요 비즈니스 로직을 담당하는 서비스 클래스
    /// </summary>
    public class ChatService
    {
        private readonly OracleDapperContext _context;
        private readonly RsaKeyService _rsaKeyService;

        /// <summary>
        /// 채팅방 참가자 간단 모델 (SP 결과 매핑용)
        /// </summary>
        public class ChatParticipant
        {
            public string User_Id { get; set; }
            public string User_Name { get; set; }
        }

        public ChatService(OracleDapperContext context, RsaKeyService rsaKeyService)
        {
            _context = context;
            _rsaKeyService = rsaKeyService;
        }

        /* ===========================================================
         * 🏗️ 채팅방 생성 (또는 기존 방 반환)
         * -----------------------------------------------------------
         * 동일한 멤버 구성이 이미 존재할 경우 기존 ROOM_ID 반환,
         * 없을 경우 SP_CREATE_OR_GET_CHAT_ROOM 호출로 신규 생성.
         * =========================================================== */
        public async Task<string> CreateOrGetChatRoomAsync(string roomName, List<string> userIds)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            await conn.OpenAsync();

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SP_CREATE_OR_GET_CHAT_ROOM";
            cmd.CommandType = CommandType.StoredProcedure;

            cmd.Parameters.Add("P_ROOM_NAME", OracleDbType.Varchar2, roomName, ParameterDirection.Input);
            cmd.Parameters.Add("P_USER_IDS_STR", OracleDbType.Varchar2, string.Join(",", userIds), ParameterDirection.Input);

            var outRoomId = new OracleParameter("P_ROOM_ID", OracleDbType.Varchar2, 50)
            {
                Direction = ParameterDirection.Output
            };
            cmd.Parameters.Add(outRoomId);

            await cmd.ExecuteNonQueryAsync();
            return outRoomId.Value?.ToString();
        }

        /* ===========================================================
         * 👥 특정 채팅방 참가자 목록 조회
         * =========================================================== */
        public async Task<IEnumerable<User>> GetRoomParticipantsAsync(string roomId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            var p = new OracleDynamicParameters();
            p.Add("P_ROOM_ID", roomId, OracleMappingType.Varchar2, ParameterDirection.Input);
            p.Add("P_CURSOR", dbType: OracleMappingType.RefCursor, direction: ParameterDirection.Output);

            return await conn.QueryAsync<User>(
                "SP_GET_ROOM_PARTICIPANTS",
                p,
                commandType: CommandType.StoredProcedure
            );
        }

        /* ===========================================================
         * 🧩 사용자가 속한 채팅방 목록 조회
         * =========================================================== */
        public async Task<IEnumerable<ChatRoom>> GetUserRoomsAsync(string userId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            var p = new OracleDynamicParameters();
            p.Add("P_USER_ID", userId, OracleMappingType.Varchar2, ParameterDirection.Input);
            p.Add("P_CURSOR", dbType: OracleMappingType.RefCursor, direction: ParameterDirection.Output);

            return await conn.QueryAsync<ChatRoom>(
                "SP_GET_USER_ROOMS", p, commandType: CommandType.StoredProcedure);
        }

        /* ===========================================================
         * 💾 메시지 저장 (AES + RSA 암호화)
         * -----------------------------------------------------------
         * 1. AES Key/IV 생성 후 메시지 암호화
         * 2. RSA 공개키로 AES Key/IV 암호화
         * 3. 메시지 및 키 정보를 DB에 저장
         * 4. MESSAGE_READS 테이블에 읽음 상태 초기화
         * =========================================================== */
        /*public async Task<ChatMessage> SaveMessageAsync(string roomId, string senderId, string content)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            // 1️⃣ AES 암호화
            var (cipherText, aesKey, iv) = CryptoHelper.EncryptWithNewKey(content);

            // 2️⃣ RSA 공개키로 AES 키+IV 암호화
            RSAParameters serverPublicKey = _rsaKeyService.GetPublicKey();
            string base64KeyIv = Convert.ToBase64String(
                CryptoHelper.EncryptKeyAndIV(aesKey, iv, serverPublicKey)
            );

            // 3️⃣ DB 저장
            var sql = @"
                INSERT INTO CHAT_MESSAGES (ROOM_ID, SENDER_ID, MESSAGE, KEY, SENT_AT)
                VALUES (:ROOM_ID, :SENDER_ID, :MESSAGE, :KEY, SYSTIMESTAMP)
                RETURNING MESSAGE_ID INTO :MESSAGE_ID";

            var param = new OracleDynamicParameters();
            param.Add("ROOM_ID", roomId);
            param.Add("SENDER_ID", senderId);
            param.Add("MESSAGE", cipherText, OracleMappingType.Clob);
            param.Add("KEY", base64KeyIv, OracleMappingType.Clob);
            param.Add("MESSAGE_ID", dbType: OracleMappingType.Int64, direction: ParameterDirection.Output);

            await conn.ExecuteAsync(sql, param);
            long messageId = param.Get<long>("MESSAGE_ID");

            // 4️⃣ 보낸 사람 읽음 처리
            await conn.ExecuteAsync(@"
                INSERT INTO MESSAGE_READS (MESSAGE_ID, USER_ID, READ_AT)
                VALUES (:MESSAGE_ID, :USER_ID, SYSTIMESTAMP)",
                new { MESSAGE_ID = messageId, USER_ID = senderId });

            // 5️⃣ 다른 참가자 unread 초기화
            await conn.ExecuteAsync(@"
                INSERT INTO MESSAGE_READS (MESSAGE_ID, USER_ID, READ_AT)
                SELECT :MESSAGE_ID, USER_ID, NULL
                  FROM CHAT_PARTICIPANTS
                 WHERE ROOM_ID = :ROOM_ID AND USER_ID <> :SENDER_ID",
                new { MESSAGE_ID = messageId, ROOM_ID = roomId, SENDER_ID = senderId });

            return new ChatMessage
            {
                Message_Id = messageId,
                Room_Id = roomId,
                Sender_Id = senderId,
                Message = content, // 평문 반환 (UI 표시용)
                Sent_At = DateTime.Now,
                IsRead = true
            };
        }*/

        public async Task<ChatMessage> SaveMessageAsync(ChatMessageDto msg, String contents = "")
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            await conn.OpenAsync();

            using var tran = conn.BeginTransaction();

            try
            {
                long messageId;
                if (msg.IsImage)
                {
                    // ✅ 이미지: 암호화 없이 파일 경로 저장
                    var sql = @"
                        INSERT INTO CHAT_MESSAGES (ROOM_ID, SENDER_ID, MESSAGE, IS_IMAGE, SENT_AT)
                        VALUES (:ROOM_ID, :SENDER_ID, :MESSAGE, 1, SYSTIMESTAMP)
                        RETURNING MESSAGE_ID INTO :MESSAGE_ID";

                    var param = new OracleDynamicParameters();
                    param.Add("ROOM_ID", msg.RoomId);
                    param.Add("SENDER_ID", msg.SenderId);
                    param.Add("MESSAGE", msg.ImageId, OracleMappingType.Clob);
                    param.Add("MESSAGE_ID", dbType: OracleMappingType.Int64, direction: ParameterDirection.Output);

                    await conn.ExecuteAsync(sql, param);
                    messageId = param.Get<long>("MESSAGE_ID");

                    // ✅ 기존 파일이 이미 CHAT_FILES에 존재하는 경우 (MESSAGE_ID 업데이트)
                    var sqlFile = @"
                        UPDATE CHAT_FILES
                           SET MESSAGE_ID = :MESSAGE_ID
                         WHERE FILE_ID = :FILE_ID";

                    await conn.ExecuteAsync(sqlFile, new
                    {
                        MESSAGE_ID = messageId,
                        FILE_ID = msg.ImageId
                    });
                }
                else
                {
                    /// 평문 선택 (우선순위: contents → msg.Content)
                    var plainText = !string.IsNullOrWhiteSpace(contents)
                        ? contents
                        : msg.Content ?? string.Empty;

                    // AES 암호화
                    var (cipherText, aesKey, iv) = CryptoHelper.EncryptWithNewKey(plainText);

                    // RSA로 AES 키+IV 암호화
                    var rsaPubKey = _rsaKeyService.GetPublicKey();
                    var encryptedKeyIv = CryptoHelper.EncryptKeyAndIV(aesKey, iv, rsaPubKey);
                    string base64KeyIv = Convert.ToBase64String(encryptedKeyIv);

                    var sql = @"
                        INSERT INTO CHAT_MESSAGES (ROOM_ID, SENDER_ID, MESSAGE, ENC_KEY, IS_IMAGE, SENT_AT)
                        VALUES (:ROOM_ID, :SENDER_ID, :MESSAGE, :ENC_KEY, 0, SYSTIMESTAMP)
                        RETURNING MESSAGE_ID INTO :MESSAGE_ID";

                    var param = new OracleDynamicParameters();
                    param.Add("ROOM_ID", msg.RoomId);
                    param.Add("SENDER_ID", msg.SenderId);
                    param.Add("MESSAGE", cipherText, OracleMappingType.Clob);
                    param.Add("ENC_KEY", base64KeyIv, OracleMappingType.Clob);
                    param.Add("MESSAGE_ID", dbType: OracleMappingType.Int64, direction: ParameterDirection.Output);

                    await conn.ExecuteAsync(sql, param);
                    messageId = param.Get<long>("MESSAGE_ID");
                }

                // ✅ 읽음 처리 (공통)
                await conn.ExecuteAsync(@"
                        INSERT INTO MESSAGE_READS (MESSAGE_ID, USER_ID, READ_AT)
                        VALUES (:MESSAGE_ID, :USER_ID, SYSTIMESTAMP)",
                    new { MESSAGE_ID = messageId, USER_ID = msg.SenderId });

                await conn.ExecuteAsync(@"
                        INSERT INTO MESSAGE_READS (MESSAGE_ID, USER_ID, READ_AT)
                        SELECT :MESSAGE_ID, USER_ID, NULL
                          FROM CHAT_PARTICIPANTS
                         WHERE ROOM_ID = :ROOM_ID AND USER_ID <> :SENDER_ID",
                    new { MESSAGE_ID = messageId, ROOM_ID = msg.RoomId, SENDER_ID = msg.SenderId });

                // ✅ 커밋
                tran.Commit();

                return new ChatMessage
                {
                    Message_Id = messageId,
                    Room_Id = msg.RoomId,
                    Sender_Id = msg.SenderId,
                    Sender_Nm = msg.SenderNm ?? msg.SenderId,
                    Message = msg.Content,
                    IsImage = msg.IsImage,
                    Sent_At = DateTime.Now,
                    File_Id = msg.ImageId,
                    File_Name = msg.FileName,
                    IsRead = true
                };
            }
            catch (Exception ex)
            {
                tran.Rollback();
                Console.WriteLine($"❌ SaveMessageAsync 오류: {ex.Message}");
                throw;
            }
        }


        /* ===========================================================
         * 📜 메시지 조회 (복호화 포함)
         * -----------------------------------------------------------
         * 1. 메시지 테이블 조회 (암호문 + 암호화된 Key/IV)
         * 2. RSA 개인키로 AES 키/IV 복호화
         * 3. AES 복호화 → 평문 메시지 반환
         * =========================================================== */
        //public async Task<IEnumerable<ChatMessage>> GetMessagesAsync(string roomId, string userId)
        //{
        //    using var conn = (OracleConnection)_context.CreateConnection();

        //    var sql = @"
        //        SELECT m.MESSAGE_ID AS Message_Id,
        //               m.ROOM_ID AS Room_Id,
        //               m.SENDER_ID AS Sender_Id,
        //               b.USER_NAME AS Sender_Nm,
        //               m.MESSAGE AS Message_Cipher,
        //               m.KEY AS Key_Iv_Cipher,
        //               m.SENT_AT AS Sent_At,
        //               CASE WHEN r.READ_AT IS NULL THEN 0 ELSE 1 END AS IsRead
        //          FROM CHAT_MESSAGES m
        //          JOIN MESSAGE_READS r ON m.MESSAGE_ID = r.MESSAGE_ID
        //          JOIN USERS b ON m.SENDER_ID = b.USER_ID
        //         WHERE m.ROOM_ID = :ROOM_ID
        //           AND r.USER_ID = :USER_ID
        //         ORDER BY m.SENT_AT";

        //    var encList = await conn.QueryAsync<EncryptedChatMessage>(
        //        sql, new { ROOM_ID = roomId, USER_ID = userId });

        //    var result = new List<ChatMessage>();

        //    foreach (var enc in encList)
        //    {
        //        try
        //        {
        //            var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
        //                Convert.FromBase64String(enc.Key_Iv_Cipher),
        //                _rsaKeyService.GetPrivateKey());

        //            string plainMessage = CryptoHelper.DecryptMessage(enc.Message_Cipher, aesKey, iv);

        //            result.Add(new ChatMessage
        //            {
        //                Message_Id = enc.Message_Id,
        //                Room_Id = enc.Room_Id,
        //                Sender_Id = enc.Sender_Id,
        //                Sender_Nm = enc.Sender_Nm,
        //                Message = plainMessage,
        //                Sent_At = enc.Sent_At,
        //                IsRead = enc.IsRead
        //            });
        //        }
        //        catch
        //        {
        //            // 복호화 실패 시 표시
        //            result.Add(new ChatMessage
        //            {
        //                Message_Id = enc.Message_Id,
        //                Room_Id = enc.Room_Id,
        //                Sender_Id = enc.Sender_Id,
        //                Sender_Nm = enc.Sender_Nm,
        //                Message = "[복호화 실패]",
        //                Sent_At = enc.Sent_At,
        //                IsRead = enc.IsRead
        //            });
        //        }
        //    }

        //    return result;
        //}

        public async Task<IEnumerable<ChatMessage>> GetMessagesAsync(string roomId, string userId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            var sql = @"
        SELECT 
            m.MESSAGE_ID       AS Message_Id,
            m.ROOM_ID          AS Room_Id,
            m.SENDER_ID        AS Sender_Id,
            u.USER_NAME        AS Sender_Nm,
            m.MESSAGE          AS Message_Cipher,
            m.ENC_KEY          AS Key_Iv_Cipher,
            m.IS_IMAGE         AS IsImage,
            m.SENT_AT          AS Sent_At,
            CASE WHEN r.READ_AT IS NULL THEN 0 ELSE 1 END AS IsRead,

            -- ✅ 이미지 메시지의 파일 정보
            f.FILE_ID          AS File_Id,
            f.FILE_NAME        AS File_Name,
            f.FILE_PATH        AS File_Path,
            f.FILE_SIZE        AS File_Size,
            f.CONTENT_TYPE     AS Content_Type

        FROM CHAT_MESSAGES m
        JOIN MESSAGE_READS r 
          ON m.MESSAGE_ID = r.MESSAGE_ID
        JOIN USERS u 
          ON m.SENDER_ID = u.USER_ID
        LEFT JOIN CHAT_FILES f 
          ON m.MESSAGE_ID = f.MESSAGE_ID

        WHERE m.ROOM_ID = :ROOM_ID
          AND r.USER_ID = :USER_ID
        ORDER BY m.SENT_AT";

            var encList = await conn.QueryAsync<EncryptedChatMessage>(
                sql, new { ROOM_ID = roomId, USER_ID = userId });

            var result = new List<ChatMessage>();

            foreach (var enc in encList)
            {
                try
                {
                    if (enc.IsImage == 1)
                    {
                        // ✅ 이미지 메시지의 경우 파일 정보 기반으로 반환
                        result.Add(new ChatMessage
                        {
                            Message_Id = enc.Message_Id,
                            Room_Id = enc.Room_Id,
                            Sender_Id = enc.Sender_Id,
                            Sender_Nm = enc.Sender_Nm,
                            Message = enc.File_Path ?? enc.Message_Cipher, // 파일 경로 우선
                            IsImage = true,
                            Sent_At = enc.Sent_At,
                            IsRead = enc.IsRead == 1, // ✅ int → bool 변환
                            File_Id = enc.File_Id,
                            File_Name = enc.File_Name,
                            File_Path = enc.File_Path,
                            File_Size = enc.File_Size,
                            Content_Type = enc.Content_Type
                        });
                        continue;
                    }

                    // ✅ 텍스트 메시지 복호화
                    var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                        Convert.FromBase64String(enc.Key_Iv_Cipher),
                        _rsaKeyService.GetPrivateKey());

                    string plainMessage = CryptoHelper.DecryptMessage(enc.Message_Cipher, aesKey, iv);

                    result.Add(new ChatMessage
                    {
                        Message_Id = enc.Message_Id,
                        Room_Id = enc.Room_Id,
                        Sender_Id = enc.Sender_Id,
                        Sender_Nm = enc.Sender_Nm,
                        Message = plainMessage,
                        IsImage = false,
                        Sent_At = enc.Sent_At,
                        IsRead = enc.IsRead == 1, // ✅ int → bool 변환
                    });
                }
                catch
                {
                    // ✅ 복호화 실패 시 표시
                    result.Add(new ChatMessage
                    {
                        Message_Id = enc.Message_Id,
                        Room_Id = enc.Room_Id,
                        Sender_Id = enc.Sender_Id,
                        Sender_Nm = enc.Sender_Nm,
                        Message = "[복호화 실패]",
                        IsImage = false,
                        Sent_At = enc.Sent_At,
                        IsRead = enc.IsRead == 1, // ✅ int → bool 변환
                    });
                }
            }

            return result;
        }


        /* ===========================================================
         * 👁 메시지 읽음 처리
         * =========================================================== */
        public async Task MarkMessageReadAsync(long messageId, string userId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();
            var p = new DynamicParameters();
            p.Add("P_MESSAGE_ID", messageId);
            p.Add("P_USER_ID", userId);
            await conn.ExecuteAsync("SP_MARK_MESSAGE_READ", p, commandType: CommandType.StoredProcedure);
        }

        /* ===========================================================
         * 🔍 채팅방 단건 조회 + 참가자 목록 포함
         * =========================================================== */
        public async Task<ChatRoom> SearchRoomAsync(string roomId)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            var roomSql = @"SELECT ROOM_ID, ROOM_NAME, CREATED_AT 
                              FROM CHAT_ROOMS 
                             WHERE ROOM_ID = :RoomId";
            var room = await conn.QueryFirstOrDefaultAsync<ChatRoom>(roomSql, new { RoomId = roomId });

            var participantsSql = @"SELECT u.USER_ID, u.USER_NAME, u.DEPT_ID
                                      FROM CHAT_PARTICIPANTS p
                                      JOIN USERS u ON p.USER_ID = u.USER_ID
                                     WHERE p.ROOM_ID = :RoomId";
            var participants = await conn.QueryAsync<User>(participantsSql, new { RoomId = roomId });

            room.Participants = participants.ToList();
            return room;
        }

        /* ===========================================================
         * 🚪 채팅방 나가기
         * -----------------------------------------------------------
         * 1️⃣ CHAT_PARTICIPANTS에서 사용자 제거
         * 2️⃣ 남은 인원 0명이면 CHAT_ROOMS 및 참가자 레코드 삭제
         * =========================================================== */
        public async Task LeaveRoomAsync(string roomId, string userId, string userName)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            // 사용자 제거
            await conn.ExecuteAsync(
                "DELETE FROM CHAT_PARTICIPANTS WHERE ROOM_ID = :RoomId AND USER_ID = :UserId",
                new { RoomId = roomId, UserId = userId });

            // 잔여 인원 확인
            int remainCount = await conn.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM CHAT_PARTICIPANTS WHERE ROOM_ID = :RoomId",
                new { RoomId = roomId });

            // 인원 0 → 방 삭제
            if (remainCount == 0)
            {
                await conn.ExecuteAsync("DELETE FROM CHAT_ROOMS WHERE ROOM_ID = :RoomId", new { RoomId = roomId });
                await conn.ExecuteAsync("DELETE FROM CHAT_PARTICIPANTS WHERE ROOM_ID = :RoomId", new { RoomId = roomId });
            }
        }

        public async Task<IEnumerable<ChatMessage>> GetMessagesPagedAsync(string roomId, string userId, DateTime? before, int take)
        {
            using var conn = (OracleConnection)_context.CreateConnection();

            var sql = @"
        SELECT * FROM (
            SELECT 
                m.MESSAGE_ID       AS Message_Id,
                m.ROOM_ID          AS Room_Id,
                m.SENDER_ID        AS Sender_Id,
                u.USER_NAME        AS Sender_Nm,
                m.MESSAGE          AS Message_Cipher,
                m.ENC_KEY          AS Key_Iv_Cipher,
                m.IS_IMAGE         AS IsImage,
                m.SENT_AT          AS Sent_At,
                CASE WHEN r.READ_AT IS NULL THEN 0 ELSE 1 END AS IsRead,
                f.FILE_ID          AS File_Id,
                f.FILE_NAME        AS File_Name,
                f.FILE_PATH        AS File_Path,
                f.FILE_SIZE        AS File_Size,
                f.CONTENT_TYPE     AS Content_Type
            FROM CHAT_MESSAGES m
            JOIN MESSAGE_READS r ON m.MESSAGE_ID = r.MESSAGE_ID
            JOIN USERS u ON m.SENDER_ID = u.USER_ID
            LEFT JOIN CHAT_FILES f ON m.MESSAGE_ID = f.MESSAGE_ID
            WHERE m.ROOM_ID = :ROOM_ID
              AND r.USER_ID = :USER_ID
              AND (:BEFORE IS NULL OR m.SENT_AT < :BEFORE)
            ORDER BY m.SENT_AT DESC
        )
        WHERE ROWNUM <= :TAKE";

            var encList = await conn.QueryAsync<EncryptedChatMessage>(
                sql, new { ROOM_ID = roomId, USER_ID = userId, BEFORE = before, TAKE = take });

            var result = new List<ChatMessage>();

            foreach (var enc in encList)
            {
                try
                {
                    if (enc.IsImage == 1)
                    {
                        result.Add(new ChatMessage
                        {
                            Message_Id = enc.Message_Id,
                            Room_Id = enc.Room_Id,
                            Sender_Id = enc.Sender_Id,
                            Sender_Nm = enc.Sender_Nm,
                            Message = enc.File_Path ?? enc.Message_Cipher,
                            IsImage = true,
                            Sent_At = enc.Sent_At,
                            IsRead = enc.IsRead == 1,
                            File_Id = enc.File_Id,
                            File_Name = enc.File_Name,
                            File_Path = enc.File_Path,
                            File_Size = enc.File_Size,
                            Content_Type = enc.Content_Type
                        });
                        continue;
                    }

                    var (aesKey, iv) = CryptoHelper.DecryptKeyAndIV(
                        Convert.FromBase64String(enc.Key_Iv_Cipher),
                        _rsaKeyService.GetPrivateKey());

                    string plainMessage = CryptoHelper.DecryptMessage(enc.Message_Cipher, aesKey, iv);

                    result.Add(new ChatMessage
                    {
                        Message_Id = enc.Message_Id,
                        Room_Id = enc.Room_Id,
                        Sender_Id = enc.Sender_Id,
                        Sender_Nm = enc.Sender_Nm,
                        Message = plainMessage,
                        IsImage = false,
                        Sent_At = enc.Sent_At,
                        IsRead = enc.IsRead == 1
                    });
                }
                catch
                {
                    result.Add(new ChatMessage
                    {
                        Message_Id = enc.Message_Id,
                        Room_Id = enc.Room_Id,
                        Sender_Id = enc.Sender_Id,
                        Sender_Nm = enc.Sender_Nm,
                        Message = "[복호화 실패]",
                        IsImage = false,
                        Sent_At = enc.Sent_At,
                        IsRead = enc.IsRead == 1
                    });
                }
            }

            // 오래된 순으로 정렬 (UI는 아래부터 위로)
            return result.OrderBy(m => m.Sent_At).ToList();
        }

    }
}