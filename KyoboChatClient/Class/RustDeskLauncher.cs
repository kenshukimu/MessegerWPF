using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;

namespace KyoboChatClient.Class
{
    public static class RustDeskLauncher
    {
        public static void Launch(string rustdeskExePath, string targetId, string password)
        {
            if (!File.Exists(rustdeskExePath))
            {
                MessageBox.Show($"RustDesk 실행 파일이 없습니다: {rustdeskExePath}", "오류",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = rustdeskExePath,
                Arguments = $"{targetId} -p {password}",
                UseShellExecute = false,
                CreateNoWindow = false
            };

            Process.Start(psi);
        }
    }
}