namespace KyoboChatClient.Models
{
    public class OrgRow
    {
        public string DEPT_ID { get; set; }
        public string DEPT_NAME { get; set; }
        public string PARENT_DEPT { get; set; }
        public int DEPT_LEVEL { get; set; }
        public int ORDER_NO { get; set; }
        public string USER_ID { get; set; }
        public string USER_NAME { get; set; }
        public string POSITION_CD { get; set; }
        public string TITLE_CD { get; set; }
        public string POSITION_NM { get; set; }
        public string TITLE_NM { get; set; }
        public string EMAIL { get; set; }
        public string PHONE { get; set; }
        public string IS_ACTIVE { get; set; }
    }

}
