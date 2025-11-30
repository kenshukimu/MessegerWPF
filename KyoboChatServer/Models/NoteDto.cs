namespace KyoboChatServer.Models
{
    public class NoteDto
    {
        public long Note_Id { get; set; }

        // 기본 정보
        public string SenderId { get; set; }
        public string SenderName { get; set; }    // 보낸 사람 이름
        public string ReceiverId { get; set; }
        public string ReceiverName { get; set; }  // 받는 사람 이름

        // 내용
        public string Title { get; set; }
        public string Content { get; set; }
        public string AttachmentPath { get; set; }
        public DateTime SentAt { get; set; }

        // 상태
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }
        public bool HasAttachment { get; set; }

        // ⭐ 수신자 즐겨찾기
        public bool IsFavorite { get; set; }
        public DateTime? FavoriteAt { get; set; }

        // ⭐ 발신자 즐겨찾기
        public bool IsSenderFavorite { get; set; }
        public DateTime? SenderFavoriteAt { get; set; }
    }
}
