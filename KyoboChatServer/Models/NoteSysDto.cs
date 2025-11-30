namespace KyoboChatServer.Models
{
    public class NoteSysDto
    {
        public long NoteSysId { get; set; }
        public string Title { get; set; }
        public string ReceiverId { get; set; }
        public string Content { get; set; }
        public string IsSend { get; set; }

        public long NoteId { get; set; }    
    }
}
