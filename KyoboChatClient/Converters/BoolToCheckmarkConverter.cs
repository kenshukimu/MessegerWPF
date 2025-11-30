using System.Globalization;
using System.Windows.Data;

namespace KyoboChatClient.Converters
{
    public class BoolToCheckmarkConverter : IValueConverter
    {
        public string CurrentUserId { get; set; } = "";

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            // Sender_Id가 null일 수도 있으므로 문자열 변환 안전 처리
            string senderId = parameter?.ToString() ?? "";

            // 내 메시지가 아니면 표시하지 않음
            if (senderId != CurrentUserId)
                return "";

            // 읽음 여부 변환
            if (value is bool isRead)
                return isRead ? "✔" : "○";

            return "○";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
            => throw new NotImplementedException();
    }
}
