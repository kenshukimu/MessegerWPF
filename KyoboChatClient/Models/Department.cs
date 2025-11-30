using System.Collections.ObjectModel;
using System.ComponentModel;

namespace KyoboChatClient.Models
{
    public class Department : INotifyPropertyChanged
    {
        public string Dept_Id { get; set; }
        public string Dept_Name { get; set; }
        public string Parent_Dept { get; set; }
        public int Dept_Level { get; set; }
        public int Order_No { get; set; }

        public ObservableCollection<Department> Children { get; set; } = new();
        public ObservableCollection<User> Users { get; set; } = new();

        /*부서먼저인 경우
        public IEnumerable<object> Items
        {
            get
            {
                foreach (var d in Children) yield return d;
                foreach (var u in Users) yield return u;
            }
        }
        */

        public IEnumerable<object> Items
        {
            get
            {
                // 사람 먼저
                foreach (var u in Users.OrderBy(x => x.User_Name))
                    yield return u;

                // 그 다음 부서
                foreach (var d in Children.OrderBy(x => x.Order_No))
                    yield return d;
            }
        }

        public Department Parent { get; set; }

        private bool _isChecked;
        public bool IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                OnPropertyChanged(nameof(IsChecked));

                // 자식 전체 반영
                foreach (var dept in Children)
                {
                    dept.Parent = this;
                    dept.IsChecked = value;
                }
                foreach (var user in Users)
                {
                    user.Parent = this;
                    user.IsChecked = value;
                }

                Parent?.UpdateCheckState();
            }
        }

        // ✅ 확장 상태 저장용 속성
        private bool _isExpanded;
        public bool IsExpanded
        {
            get => _isExpanded;
            set
            {
                if (_isExpanded == value) return;
                _isExpanded = value;
                OnPropertyChanged(nameof(IsExpanded));
            }
        }

        public void UpdateCheckState()
        {
            if (Children.Count == 0 && Users.Count == 0) return;

            bool allChecked = Children.All(d => d.IsChecked) && Users.All(u => u.IsChecked);
            _isChecked = allChecked;
            OnPropertyChanged(nameof(IsChecked));

            Parent?.UpdateCheckState();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
