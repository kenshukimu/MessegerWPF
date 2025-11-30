namespace KyoboChatClient.Models
{
    public class ChatMessage
    {
        public long Message_Id { get; set; }
        public string Room_Id { get; set; }
        public string Sender_Id { get; set; }
        public string Sender_Nm { get; set; }
        public string Message { get; set; }
        public DateTime Sent_At { get; set; }
        public bool IsRead { get; set; }

        // ✅ 읽음표시 (내 메시지일 때만 ✔/○ 표시)
        public string ReadMark
        {
            get
            {
                if (Sender_Id != Global.CurrentUserId)
                    return ""; // 상대방 메시지는 표시 안 함
                return IsRead ? "✔" : "○";
            }
        }

        public bool IsImage { get; set; } = false;
        public string? ImagePath { get; set; }

        // ✅ 추가
        public bool IsDateSeparator { get; set; } = false;
        public string? DisplayDate => IsDateSeparator ? Sent_At.ToString("yyyy-MM-dd (ddd)") : null;

        // 파일 관련
        public long? File_Id { get; set; }
        public string? File_Name { get; set; }
        public string? File_Path { get; set; }
        public long? File_Size { get; set; }
        public string? Content_Type { get; set; }

    }
}
