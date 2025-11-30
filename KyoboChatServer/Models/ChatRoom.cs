namespace KyoboChatServer.Models
{
    public class ChatRoom
    {
        public string Room_Id { get; set; }
        public string Room_Name { get; set; }
        public DateTime Created_At { get; set; }

        // ✅ 그룹채팅 지원
        public List<User> Participants { get; set; } = new();
    }
}
