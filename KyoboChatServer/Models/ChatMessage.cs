namespace KyoboChatServer.Models
{
    public class ChatMessage
    {
        public long Message_Id { get; set; }
        public string Room_Id { get; set; }
        public string Sender_Id { get; set; }
        public string? Sender_Nm { get; set; }
        public string Message { get; set; }
        public DateTime Sent_At { get; set; }
        public bool IsRead { get; set; }
        public bool IsImage { get; set; }         // ✅ 이미지 여부


        // ✅ 이미지 파일 관련 필드
        public long? File_Id { get; set; }
        public string? File_Name { get; set; }
        public string? File_Path { get; set; }
        public long? File_Size { get; set; }
        public string? Content_Type { get; set; }
    }
}
