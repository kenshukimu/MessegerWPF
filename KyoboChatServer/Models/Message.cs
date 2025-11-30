namespace KyoboChatServer.Models
{
    public class Message
    {
        public long Message_Id { get; set; }       // PK (IDENTITY 컬럼)
        public string Room_Id { get; set; }        // 채팅방 ID
        public string Sender_Id { get; set; }      // 보낸 사람
        public string Content { get; set; }        // 메시지 본문
        public string Msg_Type { get; set; }       // 메시지 타입 (text, file 등)
        public DateTime Sent_At { get; set; }      // 보낸 시각

        // 읽음 상태 (조회 시 조인으로 채움)
        public bool IsRead { get; set; } = false;
    }
}
