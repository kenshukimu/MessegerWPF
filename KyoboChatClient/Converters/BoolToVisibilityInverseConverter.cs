using System.Globalization;
using System.Windows.Data;
using System.Windows;

namespace KyoboChatClient.Converters
{
    public class BoolToVisibilityInverseConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool b && b)
                return Visibility.Collapsed; // ✅ true → 숨김
            return Visibility.Visible;       // ✅ false → 표시
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
