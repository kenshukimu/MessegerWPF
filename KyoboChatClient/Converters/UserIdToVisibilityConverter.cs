using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace KyoboChatClient.Converters
{
    public class UserIdToVisibilityConverter : IValueConverter
    {
        public string CurrentUserId { get; set; } = ""; // App 시작 시 세팅 필요

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not string senderId)
                return Visibility.Collapsed;

            if (parameter is not string target)
                return Visibility.Collapsed;

            if (string.IsNullOrEmpty(CurrentUserId))
                return Visibility.Collapsed;

            if (target == "Me")
                return senderId == CurrentUserId ? Visibility.Visible : Visibility.Collapsed;
            else
                return senderId != CurrentUserId ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotImplementedException();
    }
}
