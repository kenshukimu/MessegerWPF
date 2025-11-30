namespace KyoboChatAdmin.Models
{
    public class Department
    {
        public string Dept_Id { get; set; }
        public string Dept_Name { get; set; }
        public string Parent_Dept { get; set; }
        public int Dept_Level { get; set; }
        public int Order_No { get; set; }
    }
}
