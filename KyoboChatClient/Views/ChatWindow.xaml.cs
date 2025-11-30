using KyoboChat.Shared.Dtos;
using KyoboChatClient.Class;
using KyoboChatClient.Helpers;
using KyoboChatClient.Models;
using KyoboChatClient.Views;
using MahApps.Metro.Controls;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Win32;
using Newtonsoft.Json;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KyoboChatClient
{
    public partial class ChatWindow : MetroWindow, INotifyPropertyChanged
    {
        private readonly ChatRoom _room;
        private readonly string _currentUserId;

        public event PropertyChangedEventHandler? PropertyChanged;
        private readonly ObservableCollection<ChatMessage> _messages = new();
        public ObservableCollection<ChatMessage> Messages => _messages;

        private bool _isLoadingMessages = false;

        private ObservableCollection<User> _participants = new();
        public ObservableCollection<User> Participants
        {
            get => _participants;
            set
            {
                if (_participants != value)
                {
                    if (_participants != null)
                        _participants.CollectionChanged -= Participants_CollectionChanged;

                    _participants = value;
                    _participants.CollectionChanged += Participants_CollectionChanged;

                    OnPropertyChanged(nameof(Participants));
                    OnPropertyChanged(nameof(ParticipantsCount));
                }
            }
        }

        // ✅ 올바른 OnPropertyChanged 시그니처
        private void OnPropertyChanged(string propertyName)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));


        public string RoomId => _room.Room_Id;
        private ScrollViewer? _chatScrollViewer;
        private readonly DispatcherTimer _onlineStatusTimer;
        private DateTime? _lastMessageDate = null;

        public ChatWindow(ChatRoom room, string currentUserId)
        {
            InitializeComponent();
            _room = room;
            _currentUserId = currentUserId;
            Title = room.Room_Name;

            this.DataContext = this;

            ChatMessages.ItemsSource = _messages;

            // ✅ RichTextBox Document 보장
            if (MessageInput.Document == null)
                MessageInput.Document = new FlowDocument();

            Loaded += ChatWindow_Loaded;

            // ✅ ScrollViewer 참조
            ChatMessages.Loaded += (s, e) =>
            {
                _chatScrollViewer = FindVisualChild<ScrollViewer>(ChatMessages);
            };

            // ✅ 5초마다 온라인 상태 갱신
            _onlineStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _onlineStatusTimer.Tick += async (s, e) => await RefreshOnlineStatusAsync();
        }

        private async void ChatWindow_Loaded(object sender, RoutedEventArgs e)
        {
            var connection = SignalRService.Instance.Connection;
            if (connection == null || connection.State != HubConnectionState.Connected)
            {   
                await this.ShowAppMessageAsync("경고", "SignalR 서버에 연결되지 않았습니다.", "warning");
                return;
            }

            //connection.On<List<ChatMessage>>("LoadMessages", (messages) =>
            //{
            //    if (messages == null || messages.Count == 0)
            //        return;
            //    string targetRoomId = messages[0].Room_Id;
            //    if (targetRoomId != _room.Room_Id)
            //        return;

            //    Dispatcher.Invoke(() =>
            //    {
            //        _messages.Clear();
            //        _lastMessageDate = null;

            //        foreach (var m in messages.OrderBy(m => m.Sent_At))
            //        {
            //            var date = m.Sent_At.Date;
            //            if (_lastMessageDate == null || _lastMessageDate.Value != date)
            //            {
            //                _messages.Add(new ChatMessage
            //                {
            //                    IsDateSeparator = true,
            //                    Sent_At = date
            //                });
            //                _lastMessageDate = date;
            //            }
            //            _messages.Add(m);
            //        }
            //        ScrollToEndIfNeeded(force: true);
            //    });
            //});

            //connection.On<List<ChatMessage>>("LoadMessages", async (messages) =>
            SignalRService.Instance.LoadMessagesHandler(async (messages) =>
            {
                if (_isLoadingMessages) return;
                _isLoadingMessages = true;

                try
                {
                    if (messages == null || messages.Count == 0)
                        return;

                    string targetRoomId = messages[0].Room_Id;
                    if (targetRoomId != _room.Room_Id)
                        return;

                    await Dispatcher.InvokeAsync(() => LoadingOverlay.Visibility = Visibility.Visible, DispatcherPriority.Render);
                    await Task.Delay(100);

                    var loadedMessages = new List<ChatMessage>();
                    await Task.Run(async () =>
                    {
                        string cacheDir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                            "ZtoChatClient", "uploads", "cache", _room.Room_Id);
                        Directory.CreateDirectory(cacheDir);

                        foreach (var m in messages.OrderBy(m => m.Sent_At))
                        {
                            if (m.IsImage && m.File_Id.HasValue)
                            {
                                string fileName = $"{m.File_Id}_{m.File_Name}";
                                string localPath = Path.Combine(cacheDir, fileName);
                                if (!File.Exists(localPath))
                                {
                                    try
                                    {
                                        using var client = new HttpClient();
                                        if (!string.IsNullOrEmpty(Global.JwtToken))
                                            client.DefaultRequestHeaders.Authorization =
                                                new AuthenticationHeaderValue("Bearer", Global.JwtToken);
                                        string downloadUrl = $"{Settings.Default.BaseUrl}api/file/download/{m.File_Id}";
                                        var bytes = await client.GetByteArrayAsync(downloadUrl);
                                        await File.WriteAllBytesAsync(localPath, bytes);
                                    }
                                    catch (Exception ex)
                                    {
                                        Debug.WriteLine($"❌ 이미지 다운로드 실패: {ex.Message}");
                                    }
                                }
                                m.ImagePath = localPath;
                            }

                            loadedMessages.Add(m);
                        }
                    });

                    await Dispatcher.InvokeAsync(() =>
                    {
                        _messages.Clear();
                        _lastMessageDate = null;

                        foreach (var msg in loadedMessages.OrderBy(m => m.Sent_At))
                        {
                            var currentDate = msg.Sent_At.Date;
                            if (_lastMessageDate == null || _lastMessageDate.Value != currentDate)
                            {
                                _messages.Add(new ChatMessage
                                {
                                    IsDateSeparator = true,
                                    Sent_At = currentDate
                                });
                                _lastMessageDate = currentDate;
                            }

                            _messages.Add(msg);
                        }

                        ScrollToEndIfNeeded(force: true);
                        LoadingOverlay.Visibility = Visibility.Collapsed;
                    });
                }
                finally
                {
                    _isLoadingMessages = false;  // ✅ 무조건 false로 돌려줘야 중복 방지 완성
                }
            });


            SignalRService.Instance.RegisterSystemMessageHandler((roomId, msg) =>
            {
                if (roomId != this.RoomId) return;
                Dispatcher.Invoke(() =>
                {
                    _messages.Add(new ChatMessage
                    {
                        Sender_Nm = "시스템",
                        Message = msg,
                        Sent_At = DateTime.Now
                    });
                    ScrollToEndIfNeeded();
                });
            });

            // ✅ 백그라운드에서 참여자/메시지 로드
            _ = Task.Run(async () =>
            {
                await JoinRoomAsync();
                await LoadParticipantsAsync(_room.Room_Id);
            });

            _onlineStatusTimer.Start();
        }

        public async Task JoinRoomAsync()
        {
            var connection = SignalRService.Instance.Connection;
            if (connection != null && connection.State == HubConnectionState.Connected)
                await connection.InvokeAsync("JoinRoom", _room.Room_Id, _currentUserId);
        }

        //public void AddIncomingMessage(ChatMessage msg)
        //{
        //    if (msg.Room_Id != this.RoomId) return;
        //    Dispatcher.Invoke(() =>
        //    {
        //        var currentDate = msg.Sent_At.Date;
        //        if (_lastMessageDate == null || _lastMessageDate.Value != currentDate)
        //        {
        //            _messages.Add(new ChatMessage
        //            {
        //                IsDateSeparator = true,
        //                Sent_At = currentDate
        //            });
        //            _lastMessageDate = currentDate;
        //        }
        //        _messages.Add(msg);
        //        ScrollToEndIfNeeded();
        //    });
        //}

        public async void AddIncomingMessage(ChatMessage msg)
        {
            if (msg.Room_Id != this.RoomId)
                return;

            await Dispatcher.InvokeAsync(async () =>
            {
                // ✅ 필요할 때만 날짜 구분선 추가
                AddDateSeparatorIfNeeded(msg.Sent_At);

                // 🟦 이미지 메시지 처리 (기존 그대로)
                if (msg.IsImage && msg.File_Id.HasValue)
                {
                    try
                    {
                        string cacheDir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                            "ZtoChatClient", "uploads", "cache", msg.Room_Id);
                        Directory.CreateDirectory(cacheDir);

                        string fileName = $"{msg.File_Id}_{msg.File_Name}";
                        string localPath = Path.Combine(cacheDir, fileName);

                        if (!File.Exists(localPath))
                        {
                            using var client = new HttpClient();
                            if (!string.IsNullOrEmpty(Global.JwtToken))
                                client.DefaultRequestHeaders.Authorization =
                                    new AuthenticationHeaderValue("Bearer", Global.JwtToken);
                            string downloadUrl = $"{Settings.Default.BaseUrl}api/file/download/{msg.File_Id}";
                            var bytes = await client.GetByteArrayAsync(downloadUrl);
                            await File.WriteAllBytesAsync(localPath, bytes);
                        }
                        msg.ImagePath = localPath;
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"❌ 이미지 다운로드 실패: {ex.Message}");
                        msg.ImagePath = null;
                    }
                }

                _messages.Add(msg);
                ScrollToEndIfNeeded();
            });
        }

        // ✅ 엔터 전송 / Shift+Enter 줄바꿈
        private void MessageInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers != ModifierKeys.Shift)
            {
                _ = SendMessageAsync();
                e.Handled = true;
            }
        }

        // ✅ 새로 추가된 속성
        public int ParticipantsCount => _participants?.Count ?? 0;

        private void Participants_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            OnPropertyChanged(nameof(ParticipantsCount));
        }

        private async void SendButton_Click(object sender, RoutedEventArgs e) => await SendMessageAsync();

        //private async Task SendMessageAsync()
        //{
        //    if (string.IsNullOrWhiteSpace(MessageInput.Text)) return;
        //    var msgDto = new ChatMessageDto
        //    {
        //        RoomId = _room.Room_Id,
        //        SenderId = _currentUserId,
        //        SenderNm = Global.CurrentUserName,
        //        Content = MessageInput.Text,
        //        IsImage = false,
        //        ImageId = null,
        //        FileName = null
        //    };
        //    await SignalRService.Instance.Connection.InvokeAsync("SendChatMessage", msgDto);
        //    MessageInput.Clear();
        //    ScrollToEndIfNeeded(force: true);
        //}

        private async Task SendMessageAsync()
        {
            // ✅ FlowDocument 보장 (혹시라도 누락 방지)
            if (MessageInput.Document == null)
                MessageInput.Document = new FlowDocument();

            // ✅ RichTextBox의 내용을 정확히 추출
            //string plainText = new TextRange(
            //    MessageInput.Document.ContentStart,
            //    MessageInput.Document.ContentEnd
            //).Text?.TrimEnd('\r', '\n') ?? string.Empty;

            //string plainText = MessageInput.Text?.Trim();
            string plainText = GetRichTextWithNewlines(MessageInput);

            if (string.IsNullOrWhiteSpace(plainText))
                return;

            var msgDto = new ChatMessageDto
            {
                RoomId = _room.Room_Id,
                SenderId = _currentUserId,
                SenderNm = Global.CurrentUserName,
                Content = plainText,    // ✅ TextBox.Text → plainText
                IsImage = false,
                ImageId = null,
                FileName = null
            };

            await SignalRService.Instance.Connection.InvokeAsync("SendChatMessage", msgDto);

            // ✅ 입력창 초기화
            MessageInput.Document.Blocks.Clear();

            // ✅ 스크롤 아래로
            ScrollToEndIfNeeded(force: true);
        }

        private async Task LoadParticipantsAsync(string roomId)
        {
            try
            {
                var res = await HttpClientHelper.GetAsync($"api/chat/participants/{roomId}");
                if (!res.IsSuccessStatusCode) return;

                var json = await res.Content.ReadAsStringAsync();
                var participants = JsonConvert.DeserializeObject<List<User>>(json) ?? new();

                foreach (var p in participants)
                    if (p.User_Id == _currentUserId && !p.User_Name.Contains("(나)"))
                        p.User_Name += " (나)";

                Participants = new ObservableCollection<User>(participants);
                await RefreshOnlineStatusAsync();
            }
            catch
            {

            }
        }


        private void ScrollToEndIfNeeded(bool force = false)
        {
            if (_messages.Count == 0 || _chatScrollViewer == null) return;
            var lastItem = _messages[^1];
            bool isAtBottom = _chatScrollViewer.VerticalOffset >= _chatScrollViewer.ScrollableHeight - 10;
            if (force || isAtBottom) ChatMessages.ScrollIntoView(lastItem);
        }

        // ✅ 텍스트 복사 (우클릭)
        private void CopyText_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && item.DataContext is ChatMessage msg && !string.IsNullOrEmpty(msg.Message))
                Clipboard.SetText(msg.Message);
        }

        // ✅ 이미지 복사
        private void CopyImage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && item.DataContext is ChatMessage msg && File.Exists(msg.ImagePath))
            {
                try
                {
                    var bmp = new BitmapImage(new Uri(msg.ImagePath));
                    Clipboard.SetImage(bmp);
                }
                catch
                {
                    MessageBox.Show("이미지를 복사할 수 없습니다.", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ✅ 이미지 저장
        private void SaveImage_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && item.DataContext is ChatMessage msg && File.Exists(msg.ImagePath))
            {
                var dlg = new SaveFileDialog
                {
                    Title = "이미지 저장",
                    FileName = Path.GetFileName(msg.ImagePath),
                    Filter = "PNG 이미지|*.png|JPG 이미지|*.jpg;*.jpeg|모든 파일|*.*"
                };

                if (dlg.ShowDialog() == true)
                {
                    try
                    {
                        File.Copy(msg.ImagePath, dlg.FileName, overwrite: true);
                        MessageBox.Show("이미지가 저장되었습니다.", "완료", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"저장 실패: {ex.Message}", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
            }
        }

        // ✅ ScrollViewer 찾기 helper
        private childItem? FindVisualChild<childItem>(DependencyObject obj) where childItem : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(obj); i++)
            {
                var child = VisualTreeHelper.GetChild(obj, i);
                if (child is childItem item) return item;
                var childOfChild = FindVisualChild<childItem>(child);
                if (childOfChild != null) return childOfChild;
            }
            return null;
        }

        // ✅ 입력창 자동 높이
        //private void MessageInput_TextChanged(object sender, TextChangedEventArgs e)
        //{
        //    if (sender is TextBox tb && InputScroll != null)
        //    {
        //        tb.Measure(new Size(tb.ActualWidth, double.PositiveInfinity));
        //        double desiredHeight = Math.Clamp(tb.DesiredSize.Height, 40, 150);
        //        tb.Height = desiredHeight;
        //        InputScroll.Height = desiredHeight;
        //        InputScroll.ScrollToEnd();
        //    }
        //}

        private void MessageInput_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is Emoji.Wpf.RichTextBox rtb && InputScroll != null)
            {
                // 현재 문서 내용 크기 계산
                rtb.UpdateLayout();

                // 콘텐츠 높이 계산
                double contentHeight = rtb.Document.ContentStart.GetCharacterRect(LogicalDirection.Forward).Top;

                // 문서의 마지막 위치까지의 영역 크기 추정
                Rect endRect = rtb.Document.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
                double totalHeight = endRect.Bottom - contentHeight + 10; // 여유 padding

                // 높이 제한 (40~150)
                double desiredHeight = Math.Clamp(totalHeight, 40, 150);

                // RichTextBox 및 ScrollViewer 높이 적용
                rtb.Height = desiredHeight;
                InputScroll.Height = desiredHeight;

                // 항상 맨 아래로 스크롤
                InputScroll.ScrollToEnd();
            }
        }


        private void CustomTitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            _onlineStatusTimer.Stop();
            Settings.Default.ChatFontSize = (double)FontSizeSelector.SelectedValue;
            Settings.Default.Save();
            Close();
        }

        // ✅ 온라인 상태 갱신
        private async Task RefreshOnlineStatusAsync()
        {
            try
            {
                var res = await HttpClientHelper.GetAsync("api/user/activeUsers");
                if (!res.IsSuccessStatusCode) return;
                var json = await res.Content.ReadAsStringAsync();
                var activeUsers = JsonConvert.DeserializeObject<List<UserActive>>(json) ?? new();
                Dispatcher.Invoke(() =>
                {
                    foreach (var user in Participants)
                        user.IsOnline = activeUsers.Any(a => a.UserId == user.User_Id);
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ RefreshOnlineStatusAsync error: {ex.Message}");
            }
        }
                
        // ✅ 파일 보내기 버튼 클릭 → 쪽지 보내기 창 호출
        private void BtnFile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 참여자 목록 확인
                if (Participants == null || Participants.Count == 0)
                {
                    NotificationHelper.ShowToast("경고", "참여자가 없습니다.", "warning");
                    return;
                }

                // 나 자신은 제외 (보내는 사람 제외)
                var receivers = Participants
                    .Where(p => p.User_Id != _currentUserId)
                    .ToList();

                if (receivers.Count == 0)
                {
                    NotificationHelper.ShowToast("안내", "보낼 대상이 없습니다.", "info");
                    return;
                }

                // ✅ NoteSendWindow 호출
                var noteWindow = new NoteSendWindow(receivers)
                {
                    Owner = this
                };

                noteWindow.Title = "파일 쪽지 보내기";
                noteWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("에러", $"쪽지 창 열기 실패: {ex.Message}", "error");
            }
        }


        // ✅ 이미지 추가
        private async void BtnImage_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "이미지 선택",
                Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.gif",
                Multiselect = false
            };

            if (dlg.ShowDialog() == true)
            {
                string filePath = dlg.FileName;

                // 🟦 1️⃣ 서버 업로드
                long? imageId = await UploadFileAsync(_room.Room_Id, _currentUserId, filePath);
                if (imageId == null)
                {
                    MessageBox.Show("이미지 업로드 실패", "오류", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                // 🟩 2️. 로컬 캐시에도 복사
                try
                {
                    //string cacheDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cache", _room.Room_Id);
                    string cacheDir = Path.Combine(
                                        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                                        "ZtoChatClient", "uploads", "cache", _room.Room_Id);


                    Directory.CreateDirectory(cacheDir);

                    string fileName = Path.GetFileName(filePath);
                    string cachePath = Path.Combine(cacheDir, $"{imageId}_{fileName}");

                    if (!File.Exists(cachePath))
                        File.Copy(filePath, cachePath, overwrite: false);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"⚠️ 로컬 캐시 저장 실패: {ex.Message}");
                }

                // 🟧 3️. SignalR 메시지 전송
                var msgDto = new ChatMessageDto
                {
                    RoomId = _room.Room_Id,
                    SenderId = _currentUserId,
                    SenderNm = Global.CurrentUserName,
                    IsImage = true,
                    ImageId = imageId,
                    Content = string.Empty,
                    FileName = Path.GetFileName(filePath)
                };

                await SignalRService.Instance.Connection.InvokeAsync("SendChatMessage", msgDto);
            }
        }

        // ✅ 이모티콘 추가 관련 필드
        private EmojiWindow? _emojiWindow;

        private void BtnEmoji_Click(object sender, RoutedEventArgs e)
        {
            // 기존 이모지 창이 열려 있으면 중복 방지
            if (_emojiWindow != null && _emojiWindow.IsVisible)
            {
                _emojiWindow.Close();
                _emojiWindow = null;
                return;
            }

            // 새 이모지 창 생성
            _emojiWindow = new EmojiWindow();
            _emojiWindow.EmojiSelected += (emoji) =>
            {
                InsertEmoji(emoji);
                _emojiWindow?.Close();
                _emojiWindow = null;
            };
            _emojiWindow.Owner = this;
            _emojiWindow.WindowStartupLocation = WindowStartupLocation.Manual; // ✅ 수동 위치 지정

            // ✅ 버튼 기준 화면 좌표 계산
            if (sender is Button btn)
            {
                // 1️⃣ 화면 절대 좌표(픽셀 단위)
                Point buttonPos = btn.PointToScreen(new Point(0, 0));

                // 2️⃣ 현재 모니터 DPI 가져오기
                var source = PresentationSource.FromVisual(btn);
                double dpiX = 1.0, dpiY = 1.0;
                if (source?.CompositionTarget != null)
                {
                    dpiX = source.CompositionTarget.TransformFromDevice.M11;
                    dpiY = source.CompositionTarget.TransformFromDevice.M22;
                }

                // 3️⃣ 픽셀 → WPF 단위 변환
                double emojiWinLeft = buttonPos.X * dpiX;
                double emojiWinTop = (buttonPos.Y + btn.ActualHeight + 5) * dpiY;

                _emojiWindow.Left = emojiWinLeft;
                _emojiWindow.Top = emojiWinTop;
            }

            // ✅ 포커스 안 뺏기게 (소규모 floating 창)
            _emojiWindow.Topmost = true;
            _emojiWindow.ShowInTaskbar = false;
            _emojiWindow.ShowActivated = true;

            _emojiWindow.Show();
        }


        /// <summary>
        /// 이모티콘 클릭 시 RichTextBox에 컬러 삽입
        /// </summary>
        private void InsertEmoji(string emoji)
        {
            // 문서/문단 보장
            if (MessageInput.Document == null)
                MessageInput.Document = new FlowDocument();
            if (!MessageInput.Document.Blocks.OfType<Paragraph>().Any())
                MessageInput.Document.Blocks.Add(new Paragraph());

            // 커서 위치 보정 + 삽입
            var caret = MessageInput.CaretPosition;
            if (!caret.IsAtInsertionPosition)
                caret = caret.GetInsertionPosition(LogicalDirection.Forward);

            caret.InsertTextInRun(emoji);  // ✅ 이 한 줄이면 끝
            MessageInput.Focus();
        }


        // ✅ 이미지 클릭 시 원본 보기
        private void Image_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is System.Windows.Controls.Image img && img.DataContext is ChatMessage msg && !string.IsNullOrWhiteSpace(msg.ImagePath))
            {
                var viewer = new ImageViewerWindow(msg.ImagePath);
                viewer.Owner = this;
                viewer.ShowDialog();
            }
        }

        private async Task<long?> UploadFileAsync(string roomId, string userId, string filePath)
        {
            try
            {
                using var content = new MultipartFormDataContent();
                using var stream = File.OpenRead(filePath);
                var fileContent = new StreamContent(stream);
                fileContent.Headers.ContentType =
                    new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
                content.Add(fileContent, "file", Path.GetFileName(filePath));

                var res = await HttpClientHelper.PostAsync($"api/file/upload/{roomId}/{userId}", (HttpContent)content);
                if (!res.IsSuccessStatusCode)
                {
                    NotificationHelper.ShowToast("경고", $"파일 업로드 실패 ({res.StatusCode})", "warning");
                    return null;
                }

                var json = await res.Content.ReadAsStringAsync();
                dynamic result = Newtonsoft.Json.JsonConvert.DeserializeObject(json)!;
                return (long?)result.fileId;
            }
            catch (Exception ex)
            {
                NotificationHelper.ShowToast("에러", $"파일 업로드 실패: {ex.Message}", "error");
                return null;
            }
        }

        private string GetRichTextWithNewlines(RichTextBox rtb)
        {
            if (rtb?.Document == null)
                return string.Empty;

            var sb = new StringBuilder();

            foreach (var block in rtb.Document.Blocks)
            {
                if (block is Paragraph p)
                {
                    foreach (var inline in p.Inlines)
                    {
                        switch (inline)
                        {
                            case Run run:
                                sb.Append(run.Text);
                                break;

                            case Emoji.Wpf.EmojiInline emoji:
                                sb.Append(emoji.Text); // 😀 유지
                                break;

                            case LineBreak:
                                sb.AppendLine();
                                break;

                            case InlineUIContainer ui:
                                if (ui.Child is TextBlock tb)
                                    sb.Append(tb.Text);
                                break;
                        }
                    }
                    sb.AppendLine(); // 문단 구분
                }
            }

            return sb.ToString().TrimEnd('\r', '\n');
        }


        /// <summary>
        /// 필요할 때만 날짜 구분선을 추가한다.
        /// (이전 메시지와 날짜가 다를 때만)
        /// </summary>
        private void AddDateSeparatorIfNeeded(DateTime messageDate)
        {
            var dateOnly = messageDate.Date;
            if (_lastMessageDate != null && _lastMessageDate.Value.Date == dateOnly)
                return;

            // ✅ UI 스레드 보장
            Application.Current.Dispatcher.Invoke(() =>
            {
                _messages.Add(new ChatMessage
                {
                    IsDateSeparator = true,
                    Sent_At = dateOnly
                });
            });

            _lastMessageDate = dateOnly;
        }

        public class UserActive
        {
            public string ConnectionId { get; set; }
            public string UserId { get; set; }
            public string IpAddress { get; set; }
        }
    }
}
