namespace KyoboChatClient.Models
{
    public class NoteFileDto
    {
        public string FileId { get; set; }
        public long NoteId { get; set; }
        public string UploaderId { get; set; }
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public long FileSize { get; set; }
        public DateTime UploadedAt { get; set; }
    }
}
