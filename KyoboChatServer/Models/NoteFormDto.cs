namespace KyoboChatServer.Models
{
    public class NoteFormDto
    {
        public string Note { get; set; }   // JSON string
        public List<IFormFile> Files { get; set; }
    }
}
