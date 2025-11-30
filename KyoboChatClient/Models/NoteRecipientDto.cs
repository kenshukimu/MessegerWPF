namespace KyoboChatClient.Models
{
    public class NoteRecipientDto
    {
        public string ReceiverId { get; set; }
        public string ReceiverName { get; set; }
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }

        // 읽음 상태 문자열
        public string ReadStatus => IsRead ? "읽음" : "안 읽음";
    }
}
