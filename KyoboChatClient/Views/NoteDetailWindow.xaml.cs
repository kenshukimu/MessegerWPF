using KyoboChatClient.Class;
using KyoboChatClient.Helpers;
using KyoboChatClient.Models;
using MahApps.Metro.Controls;
using Newtonsoft.Json;
using System.IO;
using System.Windows;
using System.Windows.Input;

namespace KyoboChatClient
{
    public partial class NoteDetailWindow : MetroWindow
    {
        private readonly long _noteId;
        private readonly string _flg;
        //private readonly HttpClient _http;

        private string _senderId;
        private string _senderName;
        private string _noteContent;

        public NoteDetailWindow(long noteId, string flg)
        {
            InitializeComponent();
            _noteId = noteId;
            _flg = flg;
            //_http = new HttpClient { BaseAddress = new Uri("http://localhost:5000/") };
            //_http = Class.HttpClientFactory.Create();
            Loaded += NoteDetailWindow_Loaded;
        }

        private async void NoteDetailWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                var payload = new
                {
                    NoteId = _noteId,
                    Flg = _flg,
                    UserId = Global.CurrentUserId
                };

                //var json = JsonConvert.SerializeObject(payload);
                //var content = new StringContent(json, Encoding.UTF8, "application/json");

                //var res = await _http.PostAsync("api/note/detail", content);
                var res = await HttpClientHelper.PostAsync("api/note/detail", payload);
                if (!res.IsSuccessStatusCode)
                {
                    NotificationHelper.ShowToast("경고", "쪽지 상세를 불러올 수 없습니다.", "warning");
                    return;
                }

                var responseJson = await res.Content.ReadAsStringAsync();
                var detail = JsonConvert.DeserializeObject<NoteDetailResponse>(responseJson)!;

                // 제목 / 작성자 / 수신자 / 날짜
                TxtTitle.Text = detail.Note.Title ?? "(제목 없음)";
                TxtSender.Text = detail.Note.SenderName ?? "-";

                List<NoteRecipientDto> Recipients = detail.Recipients;

                string _recipient = string.Join(",", Recipients.Select(r => r.ReceiverName));

                TxtReceiver.Text = _recipient ?? "-";

                TxtSentAt.Text = detail.Note.SentAt.ToString("yyyy-MM-dd HH:mm");

                // ✅ 숨김 데이터 저장
                _senderId = detail.Note.SenderId;
                _senderName = detail.Note.SenderName;

                // 본문 HTML
                //await ContentView.EnsureCoreWebView2Async();

                if (App.SharedWebViewEnv == null)
                {
                    MessageBox.Show("WebView2 환경이 초기화되지 않았습니다.", "Error");
                    return;
                }

                // 전역 WebView2 환경을 그대로 사용
                await ContentView.EnsureCoreWebView2Async(App.SharedWebViewEnv);


                ContentView.NavigateToString(detail.Note.Content ?? "<p>(내용 없음)</p>");

                // 첨부파일
                LstFiles.ItemsSource = detail.Files;

                // ✅ 보낸 쪽지일 때 → 수신자 현황 표시
                if (_flg == "sent")
                {
                    RecipientsGrid.ItemsSource = detail.Recipients;
                    btn_reply.Visibility = Visibility.Collapsed;
                }
                else
                {

                    RecipientsGrid.Visibility = Visibility.Collapsed;
                    btn_reply.Visibility = Visibility.Visible;
                }
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("에러", $"서버 실패: {ex.Message}", "error");
            }
        }

        private async void LstFiles_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (LstFiles.SelectedItem is NoteFileDto file)
            {
                await DownloadFilesAsync(new[] { file });
            }
        }

        private async void DownloadFile_Click(object sender, RoutedEventArgs e)
        {
            if (LstFiles.SelectedItems.Count > 0)
            {
                var files = LstFiles.SelectedItems.Cast<NoteFileDto>().ToList();
                await DownloadFilesAsync(files);
            }
        }

        private async void BtnDownloadAll_Click(object sender, RoutedEventArgs e)
        {
            if (LstFiles.Items.Count > 0)
            {
                var files = LstFiles.Items.Cast<NoteFileDto>().ToList();
                await DownloadFilesAsync(files);
            }
            else
            {
                NotificationHelper.ShowToast("경고", $"다운로드할 첨부파일이 없습니다.", "warning");
            }
        }

        private async Task DownloadFilesAsync(IEnumerable<NoteFileDto> files)
        {
            try
            {
                string docPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                string receivePath = Path.Combine(docPath, "receiveFile");
                Directory.CreateDirectory(receivePath);

                foreach (var file in files)
                {
                    //var response = await _http.GetAsync($"api/note/file/{file.FileId}");
                    var response = await HttpClientHelper.GetAsync($"api/note/file/{file.FileId}");
                    if (!response.IsSuccessStatusCode) continue;

                    string savePath = Path.Combine(receivePath, file.FileName);
                    using var input = await response.Content.ReadAsStreamAsync();
                    using var output = new FileStream(savePath, FileMode.Create, FileAccess.Write, FileShare.None);
                    await input.CopyToAsync(output);
                }

                NotificationHelper.ShowToast("정보", $"다운로드 완료: {receivePath}", "success");
                System.Diagnostics.Process.Start("explorer.exe", receivePath);
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("에러", $"서버 실패: {ex.Message}", "error");
            }
        }
        private void CustomTitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                this.DragMove(); // 드래그 이동
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close(); // 닫기 버튼
        }

        private async void BtnReply_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // ✅ 수신자: 원래 발신자
                var receivers = new List<User>
                {
                    new User
                    {
                        User_Id = _senderId,
                        User_Name = _senderName
                    }
                };

                // ✅ 회신 제목
                string replyTitle = $"RE: {TxtTitle.Text}";

                // ✅ 본문 HTML → 순수 텍스트 가져오기 (WebView2에서)
                string replyContent = _noteContent;
                if (ContentView?.CoreWebView2 != null)
                {
                    string raw = await ContentView.CoreWebView2.ExecuteScriptAsync("document.body.innerText");
                    replyContent = JsonConvert.DeserializeObject<string>(raw);
                }

                // ✅ 줄바꿈 → <br> 변환
                replyContent = System.Net.WebUtility.HtmlEncode(replyContent); // HTML 안전하게 인코딩
                replyContent = replyContent.Replace("\n", "<br>");

                string header =
                    "---------------------<br>" +
                    $"RE: {TxtTitle.Text} {TxtSender.Text} 로 부터 ({TxtSentAt.Text}) 수신<br><br>";

                // ✅ 줄바꿈 보존된 HTML로 합치기
                string combinedContent = header +
                    $"<blockquote style='border-left:3px solid #ccc; margin:10px; padding-left:10px; color:#555;'>{replyContent}</blockquote>";

                // ✅ NoteSendWindow 호출
                var replyWindow = new NoteSendWindow(receivers, replyTitle, combinedContent);
                replyWindow.Owner = this;

                replyWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("에러", $"회신 창 열기 실패: {ex.Message}", "error");
            }
        }
    }
}
