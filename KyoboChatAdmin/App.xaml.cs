using KyoboChatAdmin.Helpers;
using Microsoft.Web.WebView2.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace KyoboChatAdmin
{
    public partial class App : Application
    {
        private static Mutex? _mutex;
        private Process _serverProcess;
        private Process? _hbbsProcess;
        private Process? _hbbrProcess;

        public static event Action<string> ServerOutputReceived;
        public static CoreWebView2Environment? SharedWebViewEnv;

        //protected override async void OnStartup(StartupEventArgs e)
        //{
        //    base.OnStartup(e);

        //    SetupGlobalExceptionHandler();

        //    // ✅ 중복 실행 방지
        //    string processName = Process.GetCurrentProcess().ProcessName;
        //    int currentPid = Process.GetCurrentProcess().Id;
        //    var running = Process.GetProcessesByName(processName)
        //                         .Where(p => p.Id != currentPid)
        //                         .ToList();

        //    Application.Current.ShutdownMode = ShutdownMode.OnLastWindowClose;

        //    if (running.Any())
        //    {
        //        //NotificationHelper.ShowToast("경고", "이미 메신저 프로그램이 실행 중입니다.", "warning");
        //        await Task.Delay(2000).ContinueWith(_ =>
        //        {
        //            Current.Dispatcher.Invoke(() => Shutdown());
        //        });
        //        MessageBox.Show("이미 메신저서버 프로그램이 실행 중입니다.");
        //        return;
        //    }

        //    // ✅ 중복 실행 체크
        //    /*if (IsAlreadyRunning())
        //    {
        //        NotificationHelper.ShowToast("⚠️ 경고", "이미 메신저서버 프로그램이 실행 중입니다.", "warning");
        //        Task.Delay(2000).ContinueWith(_ => Shutdown());
        //        return;
        //    }*/

        //    // ✅ SignalR 서버 실행
        //    //StartSignalRServer();

        //    // ✅ 앱 종료 시 서버 종료
        //    this.Exit += (s, ev) => StopSignalRServer();
        //}

        #region 전역 예외 처리
        //private void SetupGlobalExceptionHandler()
        //{
        //    this.DispatcherUnhandledException += (s, ex) =>
        //    {
        //        NotificationHelper.ShowToast("❌ 오류", ex.Exception.Message, "error");
        //        ex.Handled = true;
        //    };
        //}

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e); // 반드시 가장 먼저 호출

            bool createdNew;
            try
            {
                _mutex = new Mutex(true, @"Local\KyoboMessengerServer_SingleInstance", out createdNew);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Mutex 생성 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
                return;
            }

            if (!createdNew)
            {
                MessageBox.Show("이미 메신저 서버 프로그램이 실행 중입니다.",
                                "ZTO Messenger Server",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            // 전역 예외 처리기 등록
            SetupGlobalExceptionHandler();

            // 서버 프로세스 실행 (이미 켜져 있으면 무시)
            if (!Process.GetProcessesByName("KyoboChatServer").Any())
                StartSignalRServer();

            // 🧩 RustDesk 서버 실행
            if (!Process.GetProcessesByName("hbbs").Any() && !Process.GetProcessesByName("hbbr").Any())
                StartRustDeskServers();

            // 앱 종료 시 정리
            this.Exit += (s, ev) =>
            {
                try { _mutex?.ReleaseMutex(); } catch { }
                StopSignalRServer();
                StopRustDeskServers();
            };

            MainWindow = new MainWindow();
            MainWindow.Show();
        }

        // 예외 처리기 (옵션)
        private void SetupGlobalExceptionHandler()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
            {
                Debug.WriteLine($"[UnhandledException] {ex.ExceptionObject}");
            };
            DispatcherUnhandledException += (s, ex) =>
            {
                MessageBox.Show($"예기치 못한 오류가 발생했습니다.\n{ex.Exception.Message}",
                                "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                ex.Handled = true;
            };
        }
        #endregion

        #region 중복 실행 체크
        /*private bool IsAlreadyRunning()
        {
            string processName = Process.GetCurrentProcess().ProcessName;
            int currentPid = Process.GetCurrentProcess().Id;

            return Process.GetProcessesByName(processName)
                          .Any(p => p.Id != currentPid);
        }*/
        #endregion

        #region SignalR 서버 실행/종료
        private async void StartSignalRServer()
        {
            //MessageBox.Show("StartSignalRServer");
            try
            {
                string exePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "KyoboChatServer.exe");

                if (!File.Exists(exePath))
                {
                    NotificationHelper.ShowToast("⚠️ 서버 실행 실패", "KyoboChatServer.exe 파일이 없습니다.", "error");
                    Shutdown();
                    return;
                }

                // 이미 실행 중이면 무시
                if (Process.GetProcessesByName("KyoboChatServer").Any())
                {
                    NotificationHelper.ShowToast("ℹ️ 서버", "SignalR 서버가 이미 실행 중입니다.", "info");
                    return;
                }

                _serverProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = exePath,
                        WorkingDirectory = Path.GetDirectoryName(exePath),
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    },
                    EnableRaisingEvents = true
                };

                _serverProcess.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        ServerOutputReceived?.Invoke(e.Data);
                };

                _serverProcess.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        ServerOutputReceived?.Invoke("[오류] " + e.Data);
                };

                _serverProcess.Start();
                _serverProcess.BeginOutputReadLine();
                _serverProcess.BeginErrorReadLine();

                NotificationHelper.ShowToast("✅ 서버 실행", "SignalR 서버가 시작되었습니다.", "success");

                await InitializeWebView2Async();
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("❌ 서버 실행 오류", ex.Message, "error");
            }
        }

        public static async Task InitializeWebView2Async()
        {
            string runtimePath = null; // 시스템 공용 런타임 사용
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "KyoboChatAdmin", "WebView2Data");

            Directory.CreateDirectory(userDataFolder);

            // ✅ await 추가
            SharedWebViewEnv = await CoreWebView2Environment.CreateAsync(runtimePath, userDataFolder);

            Console.WriteLine("✅ WebView2 환경 초기화 성공");
        }

        private void StopSignalRServer()
        {
            try
            {
                if (_serverProcess != null && !_serverProcess.HasExited)
                {
                    _serverProcess.Kill();
                    _serverProcess.WaitForExit(2000);
                }
            }
            catch
            {
                // 무시
            }
            finally
            {
                _serverProcess?.Dispose();
                _serverProcess = null;
            }
        }
        #endregion

        private void StartRustDeskServers()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string hbbsPath = Path.Combine(baseDir, "hbbs.exe");
                string hbbrPath = Path.Combine(baseDir, "hbbr.exe");

                if (!File.Exists(hbbsPath) || !File.Exists(hbbrPath))
                {
                    NotificationHelper.ShowToast("⚠️ RustDesk 서버 실행 실패",
                                                    "hbbs.exe 또는 hbbr.exe 파일이 없습니다.", "error");
                    return;
                }

                // ✅ hbbs (signaling)
                _hbbsProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = hbbsPath,
                        Arguments = "-r 127.0.0.1 -k _",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    },
                    EnableRaisingEvents = true
                };
                _hbbsProcess.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        //ServerOutputReceived?.Invoke("[hbbs] " + e.Data);
                        Console.WriteLine($"[hbbs] {e.Data}");
                };

                // ✅ 표준에러 실시간 출력
                _hbbsProcess.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        Console.WriteLine($"[hbbs:ERR] {e.Data}");
                };


                _hbbsProcess.Start();
                _hbbsProcess.BeginOutputReadLine();

                _hbbsProcess.BeginErrorReadLine();

                // ✅ hbbr (relay)
                _hbbrProcess = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = hbbrPath,
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    },
                    EnableRaisingEvents = true
                };
                _hbbrProcess.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        ServerOutputReceived?.Invoke("[hbbr] " + e.Data);
                };
                _hbbrProcess.Start();
                _hbbrProcess.BeginOutputReadLine();

                NotificationHelper.ShowToast("✅ RustDesk 서버 실행", "hbbs/hbbr 서버가 시작되었습니다.", "success");
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("❌ RustDesk 실행 오류", ex.Message, "error");
            }
        }

        private void StopRustDeskServers()
        {
            try
            {
                if (_hbbsProcess != null && !_hbbsProcess.HasExited)
                {
                    _hbbsProcess.Kill(true);
                    _hbbsProcess.WaitForExit(2000);
                }

                if (_hbbrProcess != null && !_hbbrProcess.HasExited)
                {
                    _hbbrProcess.Kill(true);
                    _hbbrProcess.WaitForExit(2000);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[RustDeskStop] 종료 중 오류: {ex.Message}");
            }
            finally
            {
                _hbbsProcess?.Dispose();
                _hbbrProcess?.Dispose();
                _hbbsProcess = null;
                _hbbrProcess = null;
            }
        }
    }
}