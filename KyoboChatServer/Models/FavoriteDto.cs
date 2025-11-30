namespace KyoboChatServer.Models
{
    public class FavoriteDto
    {
        public long NoteId { get; set; }
        public string ReceiverId { get; set; }
        public bool Favorite { get; set; }
    }

}
