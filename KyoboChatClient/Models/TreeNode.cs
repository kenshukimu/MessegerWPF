using System.Collections.ObjectModel;
using System.ComponentModel;

namespace KyoboChatClient.Models
{
    public class TreeNode : INotifyPropertyChanged
    {
        public string Name { get; set; }
        public ObservableCollection<TreeNode> Children { get; set; } = new();

        private bool? _isChecked = false;
        public bool? IsChecked
        {
            get => _isChecked;
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                OnPropertyChanged(nameof(IsChecked));

                // ✅ 상위에서 내려가는 방향
                if (Children != null && Children.Count > 0 && value.HasValue)
                {
                    foreach (var child in Children)
                        child.IsChecked = value;
                }

                // ✅ 하위에서 올라가는 방향
                UpdateParent();
            }
        }

        public TreeNode Parent { get; set; }

        private void UpdateParent()
        {
            if (Parent == null) return;

            // 자식들의 상태 확인
            var childStates = Parent.Children.Select(c => c.IsChecked).Distinct().ToList();

            if (childStates.Count == 1)
            {
                // 모두 동일
                Parent._isChecked = childStates.First();
            }
            else
            {
                // 일부만 체크됨 → Indeterminate
                Parent._isChecked = null;
            }
            Parent.OnPropertyChanged(nameof(IsChecked));

            // 재귀적으로 부모 갱신
            Parent.UpdateParent();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
