using System.ComponentModel;

namespace KyoboChatClient.Models
{
    public class User : INotifyPropertyChanged
    {
        public string User_Id { get; set; }
        public string User_Name { get; set; }
        public string Dept_Id { get; set; }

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
                Parent?.UpdateCheckState();
            }
        }

        private bool _isOnline;
        public bool IsOnline
        {
            get => _isOnline;
            set
            {
                if (_isOnline == value) return;
                _isOnline = value;
                OnPropertyChanged(nameof(IsOnline));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
