using Notifications.Wpf.Core;
using System.Windows;

namespace KyoboChatClient.Helpers
{
    public static class NotificationHelper
    {
        private static readonly NotificationManager _notificationManager = new NotificationManager();

        /// <summary>
        /// 기본 토스트 알림
        /// </summary>
        public static void ShowToast(string title, string message, string type = "info")
        {
            NotificationType notifType;

            switch (type.ToLower())
            {
                case "success":
                    notifType = NotificationType.Success;
                    break;
                case "warning":
                    notifType = NotificationType.Warning;
                    break;
                case "error":
                    notifType = NotificationType.Error;
                    break;
                default:
                    notifType = NotificationType.Information;
                    break;
            }

            _notificationManager.ShowAsync(new NotificationContent
            {
                Title = title,
                Message = message,
                Type = notifType
            });
        }

        public static async Task ShowConfirmToast(string title, string message, Action? onConfirm = null)
        {
            await _notificationManager.ShowAsync(
                new NotificationContent
                {
                    Title = title,
                    Message = message,
                    Type = NotificationType.Information
                },
                expirationTime: TimeSpan.FromSeconds(5), // 5초 후 자동 닫힘
                onClick: () =>
                {
                    // 클릭 시 실행
                    onConfirm?.Invoke();

                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        var mainWin = Application.Current.Windows
                                        .OfType<MainWindow>()
                                        .FirstOrDefault();

                        if (mainWin != null)
                        {
                            mainWin.Show();
                            mainWin.WindowState = WindowState.Normal;
                            mainWin.Activate();
                        }
                    });
                });
        }
    }
}
