namespace KyoboChatClient.Models
{
    public class FileMeta
    {
        public string File_Id { get; set; }
        public string Room_Id { get; set; }
        public string Msg_Id { get; set; }
        public string Uploader_Id { get; set; }
        public string File_Name { get; set; }
        public string File_Path { get; set; }
        public long File_Size { get; set; }
        public DateTime Uploaded_At { get; set; }
    }
}
