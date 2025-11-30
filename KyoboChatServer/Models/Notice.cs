namespace KyoboChatServer.Models
{
    public class Notice
    {
        public string Notice_Id { get; set; }   // NOTICE_ID
        public string Title { get; set; }       // TITLE
        public string Content { get; set; }     // CONTENT
        public string Created_By { get; set; }  // CREATED_BY
        public DateTime Created_At { get; set; } // CREATED_AT
    }
}
