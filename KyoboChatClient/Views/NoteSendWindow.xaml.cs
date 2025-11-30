using KyoboChatClient.Class;
using KyoboChatClient.Helper;
using KyoboChatClient.Helpers;
using KyoboChatClient.Models;
using KyoboChatClient.Views;
using MahApps.Metro.Controls;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Win32;
using Newtonsoft.Json;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace KyoboChatClient
{
    public partial class NoteSendWindow : MetroWindow
    {
        private List<User> _receivers;
        private readonly List<string> _attachmentPaths = new(); // ✅ 다중 첨부 지원
        //private readonly HttpClient _http;
        private string _initialReplyContent = "";

        public NoteSendWindow(List<User> receiverList, string replyTitle = null, string replyContent = null)
        {
            InitializeComponent();
            _receivers = receiverList ?? new List<User>();

            //_http = new HttpClient { BaseAddress = new Uri("http://localhost:5000/") }; // ✅ API 서버 주소
            //_http = KyoboChatClient.Class.HttpClientFactory.Create();
            // 여러 명이면 , 로 표시
            TxtReceiver.Text = string.Join(", ", _receivers.Select(u => u.User_Name));

            // ✅ 회신 제목/본문 표시
            if (!string.IsNullOrEmpty(replyTitle))
                TxtTitle.Text = replyTitle;

            if (!string.IsNullOrEmpty(replyContent))
            {
                // 인용 표시                
                _initialReplyContent = replyContent;
            }

            Loaded += NoteSendWindow_Loaded;
        }

        private bool _isEditorInitialized = false;

        private async void NoteSendWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (App.SharedWebViewEnv == null)
                {
                    MessageBox.Show("WebView2 환경이 초기화되지 않았습니다.", "Error");
                    return;
                }

                // 전역 WebView2 환경을 그대로 사용
                await EditorView.EnsureCoreWebView2Async(App.SharedWebViewEnv);

                string htmlPath = Path.Combine(AppContext.BaseDirectory, "editor.html");
                EditorView.Source = new Uri(htmlPath);

                Console.WriteLine("✅ WebView2 Editor 초기화 완료");

                EditorView.CoreWebView2.NavigationCompleted += async (s, ev) =>
                {
                    if (!string.IsNullOrWhiteSpace(_initialReplyContent))
                    {
                        string js = $"setEditorContent({JsonConvert.SerializeObject(_initialReplyContent)});";
                        await EditorView.ExecuteScriptAsync(js);
                    }
                };

                //string runtimePath = Path.Combine(AppContext.BaseDirectory, "WebView2Runtime");

                //            // ✅ 사용자 계정 폴더 밑으로 지정 (권한 문제 해결)
                //string userDataFolder = Path.Combine(
                //    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                //    "KyoboChatClient", "WebView2Data");

                //            // 폴더가 없으면 생성
                //Directory.CreateDirectory(userDataFolder);

                //var env = await CoreWebView2Environment.CreateAsync(runtimePath, userDataFolder);
                //await EditorView.EnsureCoreWebView2Async(env);

                //string htmlPath = Path.Combine(AppContext.BaseDirectory, "editor.html");
                //EditorView.Source = new Uri(htmlPath);

                //Console.WriteLine("✅ WebView2 초기화 성공");


                //              // ✅ 이미 초기화된 경우 스킵
                //if (_isEditorInitialized || EditorView.CoreWebView2 != null)
                //    return;

                //              // ✅ CoreWebView2 생성 (비동기)
                //await EditorView.EnsureCoreWebView2Async();

                //              // ✅ 초기화 완료 후 바로 HTML 로드
                //string htmlPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "editor.html");
                //EditorView.Source = new Uri(htmlPath);
                //Console.WriteLine("✅ WebView2 Core 초기화 완료, HTML 로드 시작");

                //             // ✅ NavigationCompleted (HTML 로드 후 JS 연결 확인)
                //EditorView.CoreWebView2.NavigationCompleted += (s, e) =>
                //{
                //    if (e.IsSuccess)
                //        Console.WriteLine("✅ Editor HTML loaded successfully");
                //    else
                //        Console.WriteLine($"❌ Editor load failed: {e.WebErrorStatus}");
                //};

                _isEditorInitialized = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"WebView2 초기화 오류: {ex.Message}\n(0x{ex.HResult:X8})", "Error");
            }
        }


        // ✅ 파일 선택 (다중 선택)
        private void BtnSelectFiles_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "모든 파일 (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                foreach (var file in dlg.FileNames)
                {
                    if (!_attachmentPaths.Contains(file))
                    {
                        _attachmentPaths.Add(file);
                        LstAttachments.Items.Add(System.IO.Path.GetFileName(file));
                    }
                }
            }
        }

        // ✅ Drag Over
        private void LstAttachments_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
                e.Effects = DragDropEffects.Copy;
            else
                e.Effects = DragDropEffects.None;

            e.Handled = true;
        }

        // ✅ Drop
        private void LstAttachments_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                foreach (var file in files)
                {
                    if (!_attachmentPaths.Contains(file))
                    {
                        _attachmentPaths.Add(file);
                        LstAttachments.Items.Add(System.IO.Path.GetFileName(file));
                    }
                }
            }
        }

        // ✅ 첨부파일 삭제
        private void BtnRemoveFile_Click(object sender, RoutedEventArgs e)
        {
            var selectedItems = LstAttachments.SelectedItems.Cast<string>().ToList();
            foreach (var item in selectedItems)
            {
                int index = LstAttachments.Items.IndexOf(item);
                if (index >= 0)
                {
                    _attachmentPaths.RemoveAt(index);
                    LstAttachments.Items.Remove(item);
                }
            }
        }

        // 📌 쪽지 전송
        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TxtTitle.Text))
            {
                //await this.ShowAppMessageAsync("경고", "제목을 입력하세요.", "warning");
                NotificationHelper.ShowToast("경고", "제목을 입력하세요.", "warning");
                return;
            }

            // ✅ TinyMCE 내용 가져오기
            string result = await EditorView.ExecuteScriptAsync("getEditorContent();");
            string base64 = result.Trim('"');
            string encoded = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
            string contentText = Uri.UnescapeDataString(encoded);

            if (string.IsNullOrWhiteSpace(contentText))
            {
                //await this.ShowAppMessageAsync("경고", "내용을 입력하세요.", "warning");
                NotificationHelper.ShowToast("경고", "내용을 입력하세요.", "warning");
                return;
            }

            try
            {
                using var form = new MultipartFormDataContent();

                // JSON DTO 추가 (서버에서 string으로 받을 수 있게 text/plain 사용)
                // ✅ 여러 명 수신자 처리
                var note = new NoteCreateDto
                {
                    SenderId = Global.CurrentUserId,
                    ReceiverIds = _receivers.Select(r => r.User_Id).ToList(), // <-- List<string>
                    Title = TxtTitle.Text,
                    Note_Id = 0,
                    Content = contentText
                };
                var json = JsonHelper.ToJson(note);
                form.Add(new StringContent(json, Encoding.UTF8, "text/plain"), "Note");

                UploadProgressWindow progressWin = null;

                // 첨부파일 있으면 Progress 적용
                if (_attachmentPaths != null && _attachmentPaths.Count > 0)
                {
                    foreach (var file in _attachmentPaths)
                    {
                        var fileInfo = new FileInfo(file);
                        var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);

                        // ✅ 업로드 진행 모달 생성 (파일 하나 기준, 여러 개면 합산 가능)
                        progressWin = new UploadProgressWindow(fileInfo.Name, fileInfo.Length)
                        {
                            Owner = this
                        };
                        progressWin.Show();

                        // ✅ ProgressableStreamContent 적용
                        var fileContent = new ProgressableStreamContent(
                            fs,
                            81920, // 버퍼 크기
                            uploaded => Dispatcher.Invoke(() =>
                                progressWin.ReportProgress(uploaded)
                            ),
                            fileInfo.Length
                        );

                        form.Add(fileContent, "Files", fileInfo.Name);
                    }
                }
                else
                {
                    // ✅ 첨부 없을 때 dummy 파일 파트 추가
                    var emptyContent = new ByteArrayContent(Array.Empty<byte>());
                    emptyContent.Headers.ContentDisposition =
                        new System.Net.Http.Headers.ContentDispositionHeaderValue("form-data")
                        {
                            Name = "Files",
                            FileName = "empty.txt"
                        };
                    form.Add(emptyContent, "Files", "empty.txt");
                }

                //var res = await _http.PostAsync("api/note/send", form);
                var res = await HttpClientHelper.PostAsync("api/note/send", (HttpContent)form);

                progressWin?.Close(); // ✅ 업로드 끝나면 모달 닫기

                if (res.IsSuccessStatusCode)
                {
                    json = await res.Content.ReadAsStringAsync();
                    var _result = JsonConvert.DeserializeAnonymousType(json, new { NoteId = 0 });

                    // SignalR로 알림 전송
                    await SignalRService.Instance.Connection.InvokeAsync("ReceiveNotsDataAsync",
                        _result?.NoteId,
                        _receivers.Select(r => r.User_Id).ToList());
                }
                else
                {
                    await this.ShowAppMessageAsync("쪽지 전송 실패", "서버에서 쪽지를 저장하지 못했습니다.", "error");
                    this.Close();
                }

                if (res.IsSuccessStatusCode)
                {
                    //MessageBox.Show("쪽지를 보냈습니다.", "Info", MessageBoxButton.OK, MessageBoxImage.Information);
                    //await this.ShowAppMessageAsync("쪽지 전송 완료", "쪽지가 송신되었습니다.", "success");
                    NotificationHelper.ShowToast("쪽지 전송 완료", "쪽지가 송신되었습니다.");

                    MainWindow main = null;

                    // Case A: MainWindow가 직접 열었을 때
                    if (Owner is MainWindow directMain)
                        main = directMain;

                    // Case B: NoteDetailWindow를 거쳐서 열렸을 때
                    else if (Owner is NoteDetailWindow detail && detail.Owner is MainWindow indirectMain)
                        main = indirectMain;

                    else if (Owner is ChatWindow cw && cw.Owner is MainWindow indirectMain2)
                        main = indirectMain2;

                    if (main != null)
                        await main.LoadSentNotesAsync();

                    _attachmentPaths.Clear();
                    LstAttachments.Items.Clear();

                    this.Close();
                }
                else
                {
                    //await this.ShowAppMessageAsync("쪽지 전송 실패", "서버에서 쪽지를 저장하지 못했습니다.", "error");
                    NotificationHelper.ShowToast("쪽지 전송 실패", "서버에서 쪽지를 저장하지 못했습니다.", "error");
                    this.Close();
                }
            }
            catch (Exception ex)
            {
                //await this.ShowAppMessageAsync("서버 오류", $"서버 연결 실패: {ex.Message}", "error");
                NotificationHelper.ShowToast("서버 오류", $"서버 연결 실패: {ex.Message}", "error");
                this.Close();
            }
        }

        private void CustomTitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                this.DragMove(); // 창 이동
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close(); // 닫기 버튼
        }

        private void BtnSelectReceiver_Click(object sender, RoutedEventArgs e)
        {
            var orgWin = new OrgTreeWindow
            {
                Owner = this
            };

            if (orgWin.ShowDialog() == true)
            {
                _receivers = orgWin.SelectedUsers;
                TxtReceiver.Text = string.Join(", ", _receivers.Select(u => u.User_Name));
            }
        }
    }
}
