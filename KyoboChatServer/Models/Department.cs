namespace KyoboChatServer.Models
{
    public class Department
    {
        public string Dept_Id { get; set; }
        public string Dept_Name { get; set; }
        public string Parent_Dept { get; set; }
        public int Dept_Level { get; set; }
        public int Order_No { get; set; }

        // Flat JSON에서는 Children 사용하지 않음 (WPF에서 조립)
        public List<Department> Children { get; set; } = new();
        public List<User> Users { get; set; } = new();
    }
}
