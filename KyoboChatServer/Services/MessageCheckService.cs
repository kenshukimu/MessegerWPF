using KyoboChatServer.Data;
using KyoboChatServer.Hubs;
using KyoboChatServer.Models;
using Microsoft.AspNetCore.SignalR;
using Oracle.ManagedDataAccess.Client;
using System.Data;

namespace KyoboChatServer.Services
{
    public class MessageCheckService : BackgroundService
    {
        private readonly ILogger<MessageCheckService> _logger;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IHubContext<ChatHub> _hubContext;

        public MessageCheckService(
            ILogger<MessageCheckService> logger,
            IServiceScopeFactory scopeFactory,
            IHubContext<ChatHub> hubContext)
        {
            _logger = logger;
            _scopeFactory = scopeFactory;
            _hubContext = hubContext;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("📡 MessageCheckService started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // ✅ 스코프를 열어서 Scoped 서비스 안전하게 사용
                    using var scope = _scopeFactory.CreateScope();
                    var context = scope.ServiceProvider.GetRequiredService<OracleDapperContext>();
                    var userService = scope.ServiceProvider.GetRequiredService<UserService>();
                    var noteService = scope.ServiceProvider.GetRequiredService<NoteService>();

                    using var conn = (OracleConnection)context.CreateConnection();
                    await conn.OpenAsync(stoppingToken);

                    string sql = @"
                        SELECT MSG_ID, USER_ID, TITLE, CONTENT
                        FROM MESSAGE_TRANSMISSION_LOG
                        WHERE STATUS = 'P' 
                          AND IS_ACTIVE = 'Y'
                          AND ROWNUM <= 50
                        ";

                    using var cmd = new OracleCommand(sql, conn);
                    using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.CloseConnection);

                    var idsToUpdate = new List<long>();

                    while (await reader.ReadAsync(stoppingToken))
                    {
                        long msgId = reader.GetInt64(0);
                        string userId = reader.GetString(1);
                        string title = reader.GetString(2);
                        string content = reader.GetString(3);

                        // ✅ 수신자 리스트 구성
                        List<string> receiverIds = new() { userId };

                        // ✅ 연결된 클라이언트 ID 조회
                        var connections = await userService.GetUserConnectionsAsync(receiverIds);

                        // ✅ 쪽지 테이블에 등록
                        var noteDto = new NoteCreateDto
                        {
                            SenderId = "admin",
                            Title = title,
                            Content = content,
                            ReceiverIds = receiverIds
                        };

                        var noteId = await noteService.SendNoteAsync(noteDto);

                        var (note, files) = await noteService.GetNoteWithFilesAsync(noteId, "send", "");

                        // ✅ 각 연결된 클라이언트로 전송
                        foreach (var connId in connections) {
                            await _hubContext.Clients.Client(connId).SendAsync("ReceiveNotsData", note).ConfigureAwait(false); ;
                        }

                        idsToUpdate.Add(msgId);
                    }

                    if (idsToUpdate.Count > 0)
                    {
                        var idList = string.Join(",", idsToUpdate);
                        var updateSql = $"UPDATE MESSAGE_TRANSMISSION_LOG SET STATUS='S', COMPLETED_AT=SYSDATE WHERE MSG_ID IN ({idList})";
                        using var updateCmd = new OracleCommand(updateSql, conn);
                        await updateCmd.ExecuteNonQueryAsync(stoppingToken);

                        _logger.LogInformation($"✅ {idsToUpdate.Count} messages sent and marked as 'S'.");
                    }

                    await Task.Delay(3000, stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ MessageCheckService error occurred.");
                    await Task.Delay(5000, stoppingToken);
                }
            }
        }
    }
}