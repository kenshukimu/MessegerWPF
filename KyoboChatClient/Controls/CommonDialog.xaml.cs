using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KyoboChatClient.Controls
{
    public partial class CommonDialog : UserControl
    {
        public CommonDialog()
        {
            InitializeComponent();
        }

        public async Task<bool?> Show(string message, string type = "info", bool confirm = false)
        {
            DialogMessageText.Text = message;

            // 배경 색상 (카드 색상)
            DialogBorder.Background = type switch
            {
                "error" => new SolidColorBrush(Color.FromRgb(255, 220, 220)),   // 연한 빨강
                "warning" => new SolidColorBrush(Color.FromRgb(255, 240, 200)), // 연한 주황
                "success" => (SolidColorBrush)(new BrushConverter().ConvertFromString("#435C73")), // 짙은 네이비
                "info" => (SolidColorBrush)(new BrushConverter().ConvertFromString("#E8F0FE")),    // 연한 블루
                _ => Brushes.White
            };

            // 글자색
            DialogMessageText.Foreground = type switch
            {
                "error" => Brushes.DarkRed,
                "warning" => Brushes.DarkOrange,
                "success" => Brushes.White,   // ✅ 흰색으로 변경
                _ => Brushes.Black
            };

            // 버튼 초기화
            DialogButtonPanel.Children.Clear();

            // ✅ info 타입일 때는 자동 닫힘 (1초 후)
            if (type == "info")
            {
                DialogHost.IsOpen = true;
                await Task.Delay(1000);
                DialogHost.IsOpen = false;
                return null;
            }

            var tcs = new TaskCompletionSource<bool?>();

            if (confirm)
            {
                DialogButtonPanel.Children.Add(CreateButton("예", Brushes.DarkRed, () =>
                {
                    DialogHost.IsOpen = false;
                    tcs.TrySetResult(true);
                }));

                DialogButtonPanel.Children.Add(CreateButton("아니오", Brushes.Gray, () =>
                {
                    DialogHost.IsOpen = false;
                    tcs.TrySetResult(false);
                }));
            }
            else
            {
                DialogButtonPanel.Children.Add(CreateButton("확인", Brushes.DarkRed, () =>
                {
                    DialogHost.IsOpen = false;
                    tcs.TrySetResult(null);
                }));
            }

            DialogHost.IsOpen = true;
            return await tcs.Task;
        }

        private Button CreateButton(string text, Brush color, Action onClick)
        {
            var button = new Button
            {
                Content = text,
                Width = 100,
                Height = 36,
                Margin = new Thickness(8, 0, 8, 0),
                Background = Brushes.Transparent,
                BorderBrush = color,
                Foreground = color,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };

            // 버튼 스타일 정의
            var style = new Style(typeof(Button));

            // ✅ ControlTemplate 직접 생성
            var template = new ControlTemplate(typeof(Button));

            // Border
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "border";
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(2));

            // ✅ TemplateBindingExtension 은 SetValue 로 적용해야 함
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));

            // ContentPresenter
            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            contentFactory.SetValue(ContentPresenter.MarginProperty, new Thickness(4, 0, 4, 0));

            // Border 안에 Content 넣기
            borderFactory.AppendChild(contentFactory);

            template.VisualTree = borderFactory;

            style.Setters.Add(new Setter(Button.TemplateProperty, template));

            // 마우스 오버 시 반전
            var triggerHover = new Trigger
            {
                Property = Button.IsMouseOverProperty,
                Value = true
            };
            triggerHover.Setters.Add(new Setter(Button.BackgroundProperty, color));
            triggerHover.Setters.Add(new Setter(Button.ForegroundProperty, Brushes.White));

            style.Triggers.Add(triggerHover);

            // 스타일 적용
            button.Style = style;

            // 클릭 이벤트
            button.Click += (s, e) => onClick();

            return button;
        }

    }
}
