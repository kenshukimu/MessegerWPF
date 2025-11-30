namespace KyoboChatServer.Models
{
    public class NoteRecipientDto
    {
        public string ReceiverId { get; set; }
        public string ReceiverName { get; set; }
        public bool IsRead { get; set; }
        public DateTime? ReadAt { get; set; }

        public bool IsFavorite { get; set; }
        public DateTime? FavoriteAt { get; set; }
    }
}
