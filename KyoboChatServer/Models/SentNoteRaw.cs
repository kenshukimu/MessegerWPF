namespace KyoboChatServer.Models
{
    public class SentNoteRaw
    {
        public long NOTE_ID { get; set; }
        public string SENDER_ID { get; set; }
        public string SENDER_NAME { get; set; }
        public string TITLE { get; set; }
        public DateTime SENT_AT { get; set; }
        public string RECEIVER_NAMES { get; set; }
        public string HAS_FILE { get; set; }
    }

}
