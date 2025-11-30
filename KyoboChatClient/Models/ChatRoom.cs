namespace KyoboChatClient.Models
{
    public class ChatRoom
    {
        public string Room_Id { get; set; }
        public string Room_Name { get; set; }
        public DateTime Created_At { get; set; }

        // ✅ 그룹채팅 지원
        public List<User> Participants { get; set; } = new();

        // 메시지는 "보낸사람: 내용" 형태로 저장
        //public List<string> Messages { get; set; } = new();
    }
}
