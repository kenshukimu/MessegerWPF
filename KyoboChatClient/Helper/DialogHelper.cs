using MahApps.Metro.Controls;
using MahApps.Metro.Controls.Dialogs;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

public static class DialogHelper
{
    //private const double LoginWindowWidth = 380; // ✅ 로그인 창 너비와 동일하게 고정

    /// <summary>
    /// 간단 메시지 다이얼로그 (info/success 자동 닫힘, error/warning 확인 버튼)
    /// </summary>
    public static async Task ShowAppMessageAsync(
        this MetroWindow window,
        string title,
        string message,
        string type = "info",
        int autoCloseMs = 1500)
    {
        // CustomDialog (외부 반투명 배경)
        var dialog = new CustomDialog
        {
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), // 어두운 반투명 오버레이
            Foreground = Brushes.Black
        };

        string prefix = type switch
        {
            "error" => "✖ ",
            "warning" => "⚠ ",
            "success" => "✔ ",
            _ => "ⓘ "
        };

        string displayMessage = message.Replace("\r", " ").Replace("\n", " ");
        if (type == "error")
        {
            var lines = message.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
            displayMessage = lines.Length > 2
                ? string.Join(Environment.NewLine, lines.Take(2)) + " ..."
                : string.Join(Environment.NewLine, lines);
        }

        // 본문 Panel
        var panel = new StackPanel
        {
            //Margin = new Thickness(0),
            //HorizontalAlignment = HorizontalAlignment.Center

            Margin = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        // 제목 (한 줄 고정, 길면 …)
        panel.Children.Add(new TextBlock
        {
            Text = prefix + title,
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            FontFamily = new FontFamily("Pretendard"),
            Margin = new Thickness(0, 0, 0, 10),
            TextAlignment = TextAlignment.Center,
            Foreground = type switch
            {
                "error" => Brushes.DarkRed,
                "warning" => Brushes.DarkOrange,
                "success" => Brushes.DarkGreen,
                _ => Brushes.DarkBlue
            },
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        // 메시지 (줄바꿈 허용 → 세로 확장)
        panel.Children.Add(new TextBlock
        {
            Text = displayMessage,
            FontSize = 15,
            FontFamily = new FontFamily("Pretendard"),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(0)
        });

        // 버튼 (error, warning 은 확인 버튼)
        if (type == "error" || type == "warning")
        {
            var okButton = new Button
            {
                Content = "확인",
                Margin = new Thickness(0, 20, 0, 0),
                Padding = new Thickness(20, 5, 20, 5),
                HorizontalAlignment = HorizontalAlignment.Center,
                Background = Brushes.White,
                BorderBrush = type == "error" ? Brushes.DarkRed : Brushes.DarkOrange,
                Foreground = type == "error" ? Brushes.DarkRed : Brushes.DarkOrange
            };
            okButton.Click += async (s, e) =>
            {
                await window.HideMetroDialogAsync(dialog);
            };
            panel.Children.Add(okButton);
        }

        // 안쪽 Border (로그인 창 너비와 동일)
        var innerBorder = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(2),
            //BorderBrush = Brushes.Red,
            //Background = new SolidColorBrush(Color.FromArgb(240, 255, 220, 220)),
            Margin = new Thickness(20),   // ✅ 양옆 여백만 조금 주고 꽉 채움
            Child = panel,
            BorderBrush = type switch
            {
                "error" => Brushes.Red,
                "warning" => Brushes.Orange,
                "success" => Brushes.Green,
                _ => Brushes.Gray
            },
            Background = type switch
            {
                "error" => new SolidColorBrush(Color.FromArgb(240, 255, 220, 220)), // 연한 빨강
                "warning" => new SolidColorBrush(Color.FromArgb(240, 255, 240, 200)), // 연한 주황
                "success" => new SolidColorBrush(Color.FromArgb(240, 220, 255, 220)), // 연한 초록
                _ => Brushes.White
            },
            MinWidth = 300,   // 최소 300px 보장
            MaxWidth = 600,   // 메시지가 길면 최대 600px까지만 늘어남
            MinHeight = 120   // 너무 작아지지 않도록 최소 높이 확보
        };

        var container = new Grid
        {
            Margin = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center
        };
        container.Children.Add(innerBorder);

        dialog.Content = container;

        await window.ShowMetroDialogAsync(dialog);

        if (type == "info" || type == "success")
        {
            await Task.Delay(autoCloseMs);
            await window.HideMetroDialogAsync(dialog);
        }
    }

    /// <summary>
    /// 확인/취소 다이얼로그 (예/아니오 버튼)
    /// </summary>
    public static async Task<bool> ShowConfirmAsync(
        this MetroWindow window,
        string title,
        string message,
        string type = "warning")
    {
        var dialog = new CustomDialog
        {
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), // 어두운 반투명
            Foreground = Brushes.Black
        };

        string prefix = type switch
        {
            "error" => "✖ ",
            "warning" => "⚠ ",
            _ => "ⓘ "
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(10),
            HorizontalAlignment = HorizontalAlignment.Center
        };

        // 제목 (한 줄 고정, 길면 …)
        panel.Children.Add(new TextBlock
        {
            Text = prefix + title,
            FontSize = 18,
            FontWeight = FontWeights.Bold,
            FontFamily = new FontFamily("Pretendard"),
            Margin = new Thickness(0, 0, 0, 10),
            TextAlignment = TextAlignment.Center,
            Foreground = type == "error" ? Brushes.DarkRed : Brushes.DarkOrange,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        });

        // 메시지 (줄바꿈 허용 → 세로 확장)
        panel.Children.Add(new TextBlock
        {
            Text = message.Replace("\r", " ").Replace("\n", " "),
            FontSize = 15,
            FontFamily = new FontFamily("Pretendard"),
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
        });

        // 버튼 컨테이너
        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 20, 0, 0)
        };

        var tcs = new TaskCompletionSource<bool>();

        // 예 버튼
        var yesButton = new Button
        {
            Content = "예",
            Margin = new Thickness(5, 0, 5, 0),
            Padding = new Thickness(20, 5, 20, 5),
            MinWidth = 80,
            Background = Brushes.White,
            BorderBrush = type == "error" ? Brushes.DarkRed : Brushes.DarkOrange,
            Foreground = type == "error" ? Brushes.DarkRed : Brushes.DarkOrange
        };
        yesButton.Click += async (s, e) =>
        {
            await window.HideMetroDialogAsync(dialog);
            tcs.TrySetResult(true);
        };

        // 아니오 버튼
        var noButton = new Button
        {
            Content = "아니오",
            Margin = new Thickness(5, 0, 5, 0),
            Padding = new Thickness(20, 5, 20, 5),
            MinWidth = 80,
            Background = Brushes.White,
            BorderBrush = Brushes.Gray,
            Foreground = Brushes.Gray
        };
        noButton.Click += async (s, e) =>
        {
            await window.HideMetroDialogAsync(dialog);
            tcs.TrySetResult(false);
        };

        buttonPanel.Children.Add(yesButton);
        buttonPanel.Children.Add(noButton);
        panel.Children.Add(buttonPanel);

        // 안쪽 Border (로그인 창 너비와 동일)
        var innerBorder = new Border
        {
            //Width = LoginWindowWidth,
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(2),
            BorderBrush = type == "error" ? Brushes.Red : Brushes.Orange,
            Background = type switch
            {
                "error" => new SolidColorBrush(Color.FromArgb(240, 255, 220, 220)),
                "warning" => new SolidColorBrush(Color.FromArgb(240, 255, 240, 200)),
                _ => Brushes.White
            },
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = panel,
            MinWidth = 300,   // 최소 300px 보장
            MaxWidth = 600,   // 메시지가 길면 최대 600px까지만 늘어남
            MinHeight = 120   // 너무 작아지지 않도록 최소 높이 확보
        };

        var container = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        container.Children.Add(innerBorder);

        dialog.Content = container;

        await window.ShowMetroDialogAsync(dialog);

        return await tcs.Task;
    }
}
