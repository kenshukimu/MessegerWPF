using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace KyoboChatClient.Converters
{
    public class BoolToFontWeightConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isRead)
                return isRead ? FontWeights.Normal : FontWeights.Bold;
            // 읽음 = Normal, 안읽음 = Bold
            return FontWeights.Normal;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
