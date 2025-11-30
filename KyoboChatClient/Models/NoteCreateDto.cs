namespace KyoboChatClient.Models
{
    public class NoteCreateDto
    {
        public string SenderId { get; set; }

        // ✅ 여러 명 수신자 지원
        public List<string> ReceiverIds { get; set; } = new List<string>();

        public string Title { get; set; }
        public string Content { get; set; }

        public long Note_Id { get; set; }

        // 첨부파일 경로 리스트
        public List<string> Attachments { get; set; } = new List<string>();
    }
}
