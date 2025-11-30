using System.Windows;

namespace KyoboChatClient
{
    public static class Global
    {
        public static string CurrentUserId { get; set; } = "";
        public static string CurrentUserName { get; set; } = "";
        public static string JwtToken { get; set; } = ""; // ✅ 토큰 저장
        public static string RefreshToken { get; set; }
        public static string ConnectIp { get; set; } = "";

        /// <summary>
        /// ✅ 현재 사용자를 로그아웃시키고 로그인 창을 다시 보여준다.
        /// </summary>
        public static void LogoutAndShowLoginWindow()
        {
            try
            {
                var exe = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
                System.Diagnostics.Process.Start(exe!); // 새 인스턴스 실행
                Application.Current.Shutdown();         // 현재 앱 종료
            }
            catch (Exception ex)
            {
                MessageBox.Show("자동 재시작 실패\n" + ex.Message);
            }
        }
    }
}