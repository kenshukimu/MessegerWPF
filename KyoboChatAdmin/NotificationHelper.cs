using Notifications.Wpf.Core;

namespace KyoboChatAdmin.Helpers
{
    public static class NotificationHelper
    {
        private static readonly NotificationManager _notificationManager = new NotificationManager();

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
    }
}
