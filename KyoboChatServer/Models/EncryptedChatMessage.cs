namespace KyoboChatServer.Models
{
    // DB에서 직접 매핑하는 모델
    public class EncryptedChatMessage
    {
        public long Message_Id { get; set; }
        public string Room_Id { get; set; } = "";
        public string Sender_Id { get; set; } = "";
        public string Sender_Nm { get; set; } = "";
        public string Message_Cipher { get; set; } = "";
        public string? Key_Iv_Cipher { get; set; }
        public int IsImage { get; set; }
        public DateTime Sent_At { get; set; }
        public int IsRead { get; set; }

        // 파일 관련
        public long? File_Id { get; set; }
        public string? File_Name { get; set; }
        public string? File_Path { get; set; }
        public long? File_Size { get; set; }
        public string? Content_Type { get; set; }
    }
}
