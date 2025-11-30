namespace KyoboChatServer.Models
{
    public class NoteCreateDto
    {
        public string SenderId { get; set; }

        // ✅ 여러 명 수신자 지원
        public List<string> ReceiverIds { get; set; } = new List<string>();

        public long Note_Id { get; set; }

        public string Title { get; set; }
        public string Content { get; set; }
    }
}
