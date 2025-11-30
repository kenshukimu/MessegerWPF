namespace KyoboChatServer.Models
{
    public class SearchCriteria
    {
        public string UserId { get; set; }
        public string UserName { get; set; }
        public string Type { get; set; }
        public string Keyword { get; set; }
        public bool FavoriteOnly { get; set; } = false;
    }
}
