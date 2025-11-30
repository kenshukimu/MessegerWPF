namespace KyoboChatClient.Models
{
    public class NoteDetailResponse
    {
        public NoteDto Note { get; set; }
        public List<NoteFileDto> Files { get; set; }
        public List<NoteRecipientDto> Recipients { get; set; }
    }
}
