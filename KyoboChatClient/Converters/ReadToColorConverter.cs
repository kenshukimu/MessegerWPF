using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace KyoboChatClient.Converters
{
    /// <summary>
    /// ✅ 읽음 여부에 따라 텍스트 색상 변경
    /// - true: LightGreen
    /// - false: Gray
    /// </summary>
    public class ReadToColorConverter : IValueConverter
    {
        private static readonly SolidColorBrush ReadBrush = new SolidColorBrush(Colors.LightGreen);
        private static readonly SolidColorBrush UnreadBrush = new SolidColorBrush(Colors.Gray);

        static ReadToColorConverter()
        {
            // ✅ 성능 향상용: Freezable 객체 고정 (렌더링 캐시)
            ReadBrush.Freeze();
            UnreadBrush.Freeze();
        }

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool isRead)
                return isRead ? ReadBrush : UnreadBrush;

            return UnreadBrush; // 기본값
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => Binding.DoNothing;
    }
}
