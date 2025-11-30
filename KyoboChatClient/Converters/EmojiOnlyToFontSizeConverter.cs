using System.Globalization;
using System.Windows.Data;

namespace KyoboChatClient.Converters
{
    public class EmojiOnlyToFontSizeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            string text = value as string;
            if (string.IsNullOrWhiteSpace(text)) return 14;

            // 유니코드 이모지 체크 (간단 버전: 글자가 전부 SurrogatePair일 경우)
            bool isEmojiOnly = text.All(c => char.IsSurrogate(c));
            return isEmojiOnly ? 40 : 14; // 이모지만 있으면 크게
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }

}
