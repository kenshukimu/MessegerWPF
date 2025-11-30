using KyoboChatClient.Class;
using KyoboChatClient.Helpers;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;

namespace KyoboChatClient
{
    /// <summary>
    /// KyoboChatClient App.xaml.cs
    /// - 전역 WebView2 환경 초기화
    /// - 중복 실행 방지
    /// - 예외 처리
    /// </summary>
    public partial class App : Application
    {
        // ✅ 전역 WebView2 환경 (모든 WebView2 컨트롤에서 공유)
        public static CoreWebView2Environment? SharedWebViewEnv;
        private static Mutex? _mutex;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // ✅ 전역 예외 처리
            this.DispatcherUnhandledException += (s, ex) =>
            {
                MessageBox.Show($"Unhandled Exception: {ex.Exception.Message}", "Error");
                ex.Handled = true;
            };

            bool createdNew;
            try
            {
                _mutex = new Mutex(true, @"Local\KyoboMessenger_SingleInstance", out createdNew);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Mutex 생성 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
                return;
            }

            if (!createdNew)
            {
                MessageBox.Show("이미 메신저 프로그램이 실행 중입니다.",
                                "ZTO Messenger Client",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            // 앱 종료 시 정리
            this.Exit += (s, ev) =>
            {
                try { _mutex?.ReleaseMutex(); } catch { }
            };

            //// ✅ 중복 실행 방지
            //string processName = Process.GetCurrentProcess().ProcessName;
            //int currentPid = Process.GetCurrentProcess().Id;
            //var running = Process.GetProcessesByName(processName)
            //                     .Where(p => p.Id != currentPid)
            //                     .ToList();

            //Application.Current.ShutdownMode = ShutdownMode.OnLastWindowClose;

            //if (running.Any())
            //{
            //    //NotificationHelper.ShowToast("경고", "이미 메신저 프로그램이 실행 중입니다.", "warning");
            //    await Task.Delay(2000).ContinueWith(_ =>
            //    {
            //        Current.Dispatcher.Invoke(() => Shutdown());
            //    });
            //    MessageBox.Show("이미 메신저 프로그램이 실행 중입니다.");
            //    return;
            //}

            // ✅ WebView2 전역 환경 초기화
            try
            {
                //string runtimePath = Path.Combine(AppContext.BaseDirectory, "WebView2Runtime");

                //// 권한 문제 해결용 사용자 데이터 경로
                //string userDataFolder = Path.Combine(
                //    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                //    "KyoboChatClient", "WebView2Data");

                //Directory.CreateDirectory(userDataFolder);

                //SharedWebViewEnv = await CoreWebView2Environment.CreateAsync(runtimePath, userDataFolder);
                //Console.WriteLine($"✅ WebView2 환경 초기화 성공");
                //Console.WriteLine($"   RuntimePath : {runtimePath}");
                //Console.WriteLine($"   UserDataFolder : {userDataFolder}");

                // ✅ 시스템 전역 WebView2 런타임 사용 (runtimePath = null)
                string runtimePath = null;

                // ✅ 사용자 데이터 폴더 (권한 문제 방지)
                string userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "KyoboChatClient", "WebView2Data");

                Directory.CreateDirectory(userDataFolder);

                // ✅ CreateAsync(runtimePath=null) → 공용 WebView2 런타임 사용
                SharedWebViewEnv = await CoreWebView2Environment.CreateAsync(runtimePath, userDataFolder);

                Console.WriteLine("✅ WebView2 (Evergreen) 환경 초기화 성공");
                Console.WriteLine($"   UserDataFolder : {userDataFolder}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"WebView2 초기화 실패: {ex.Message}\n(0x{ex.HResult:X8})", "Error");
            }

            // ✅ 로그인 → 메인
            var login = new LoginWindow();
            login.Show();

            //if (login.ShowDialog() == true)
            //{
            //    var main = new MainWindow();
            //    main.Show();
            //}
            //else
            //{
            //    Shutdown();
            //}
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                var connection = SignalRService.Instance.Connection;
                if (connection != null && connection.State == HubConnectionState.Connected)
                {
                    connection.StopAsync().Wait();
                    connection.DisposeAsync().AsTask().Wait();
                    //Console.WriteLine("✅ App 종료 시 SignalR 연결 해제 완료");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[OnExit 오류] {ex.Message}");
            }
            base.OnExit(e);
        }

    }
}
