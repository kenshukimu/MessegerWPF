using KyoboChat.Shared.Dtos;
using KyoboChatClient.Class;
using KyoboChatClient.Helper;
using KyoboChatClient.Models;
using KyoboChatClient.Views;
using Microsoft.AspNetCore.SignalR.Client;
using Newtonsoft.Json;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KyoboChatClient.Controls
{
    public partial class OrgTreeView : UserControl
    {
        private DateTime _lastRefresh = DateTime.MinValue;

        public OrgTreeView()
        {
            InitializeComponent();

            Loaded += async (s, e) =>
            {
                await LoadOrganizationFromApi();
                await InitSignalR();
            };
        }

        /// <summary>
        /// ✅ 서버에서 조직도 JSON 로드 + 기존 트리 상태 유지
        /// </summary>
        private async Task LoadOrganizationFromApi()
        {
            try
            {
                var expandedBefore = GetExpandedDepartments();
                var checkedUserIdsBefore = GetCheckedUserIds();

                var res = await HttpClientHelper.GetAsync("api/organization/flat");
                if (!res.IsSuccessStatusCode)
                {
                    MessageBox.Show("조직도 불러오기 실패");
                    return;
                }

                var json = await res.Content.ReadAsStringAsync();
                var rows = JsonConvert.DeserializeObject<List<OrgRow>>(json);
                var roots = BuildTree(rows);

                RestoreState(roots, expandedBefore, checkedUserIdsBefore);
                OrgTree.ItemsSource = roots;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"오류: {ex.Message}");
            }
        }

        /// <summary>
        /// ✅ Flat → 트리 변환
        /// </summary>
        private List<Department> BuildTree(List<OrgRow> rows)
        {
            var deptDict = new Dictionary<string, Department>();
            var users = new List<User>();

            foreach (var row in rows)
            {
                if (!deptDict.ContainsKey(row.DEPT_ID))
                {
                    deptDict[row.DEPT_ID] = new Department
                    {
                        Dept_Id = row.DEPT_ID,
                        Dept_Name = row.DEPT_NAME,
                        Parent_Dept = row.PARENT_DEPT,
                        Dept_Level = row.DEPT_LEVEL,
                        Order_No = row.ORDER_NO
                    };
                }

                if (!string.IsNullOrEmpty(row.USER_ID))
                {
                    users.Add(new User
                    {
                        User_Id = row.USER_ID,
                        User_Name = $"{row.USER_NAME} {row.POSITION_NM}",
                        Dept_Id = row.DEPT_ID
                    });
                }
            }

            foreach (var u in users)
            {
                if (deptDict.TryGetValue(u.Dept_Id, out var dept))
                {
                    dept.Users.Add(u);
                    u.Parent = dept;
                }
            }

            var roots = new List<Department>();
            foreach (var dept in deptDict.Values.OrderBy(d => d.Order_No))
            {
                if (string.IsNullOrEmpty(dept.Parent_Dept))
                    roots.Add(dept);
                else if (deptDict.TryGetValue(dept.Parent_Dept, out var parent))
                {
                    parent.Children.Add(dept);
                    dept.Parent = parent;
                }
            }

            return roots;
        }

        /// <summary>
        /// ✅ SignalR 초기화 및 이벤트 등록
        /// </summary>
        private async Task InitSignalR()
        {
            try
            {
                var connection = SignalRService.Instance.Connection;
                if (connection == null || connection.State != HubConnectionState.Connected)
                {
                    Console.WriteLine("[Error] SignalR 연결 없음. 로그인 확인 필요");
                    return;
                }

                // ✅ 사용자 접속/퇴장 이벤트
                SignalRService.Instance.RegisterUserStatusHandler((userId, isOnline, ipAdress) =>
                {
                    Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        var user = FindUserInTree(userId);
                        if (user != null)
                            user.IsOnline = isOnline;
                    });
                });

                // ✅ 사용자 이름 변경/정보 변경 이벤트
                SignalRService.Instance.ChangeUserStatusHandler(async (userId, userName) =>
                {
                    if ((DateTime.Now - _lastRefresh).TotalSeconds < 2)
                        return;

                    _lastRefresh = DateTime.Now;

                    await Application.Current.Dispatcher.InvokeAsync(async () =>
                    {
                        await LoadOrganizationFromApi(); // 트리 전체 갱신

                        if (userId.Equals(Global.CurrentUserId))
                            Global.CurrentUserName = userName;

                        var onlineUsers = await SignalRService.Instance.GetOnlineUsersAsync();
                        foreach (var uid in onlineUsers)
                        {
                            var user = FindUserInTree(uid);
                            if (user != null)
                                user.IsOnline = true;
                        }

                        if (Window.GetWindow(this) is MainWindow main)
                            main.UpdateLoginInfo();
                    });
                });

                // ✅ 로그인 직후 온라인 사용자 표시
                var onlineList = await SignalRService.Instance.GetOnlineUsersAsync();
                foreach (var uid in onlineList)
                {
                    var user = FindUserInTree(uid);
                    if (user != null)
                        user.IsOnline = true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Error] 온라인 사용자 초기 조회 실패: {ex.Message}");
            }
        }

        // =======================
        // 🔹 UI 유틸리티
        // =======================

        private User FindUserInTree(string userId)
        {
            if (OrgTree.ItemsSource is not IEnumerable<Department> roots) return null;

            foreach (var dept in roots)
            {
                var u = FindUserRecursive(dept, userId);
                if (u != null) return u;
            }
            return null;
        }

        private User FindUserRecursive(Department dept, string userId)
        {
            foreach (var u in dept.Users)
                if (u.User_Id == userId) return u;

            foreach (var child in dept.Children)
            {
                var found = FindUserRecursive(child, userId);
                if (found != null) return found;
            }

            return null;
        }

        private static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T tChild)
                    return tChild;
                var result = FindVisualChild<T>(child);
                if (result != null)
                    return result;
            }
            return null;
        }

        private static T VisualUpwardSearch<T>(DependencyObject source) where T : DependencyObject
        {
            while (source != null && source is not T)
                source = VisualTreeHelper.GetParent(source);
            return source as T;
        }

        // =======================
        // 🔹 트리 상태 저장/복원
        // =======================

        private HashSet<string> GetExpandedDepartments()
        {
            var expanded = new HashSet<string>();
            if (OrgTree.ItemsSource is IEnumerable<Department> roots)
                foreach (var dept in roots)
                    CollectExpanded(dept, expanded);
            return expanded;
        }

        private void CollectExpanded(Department dept, HashSet<string> expanded)
        {
            if (dept.IsExpanded)
                expanded.Add(dept.Dept_Id);
            foreach (var child in dept.Children)
                CollectExpanded(child, expanded);
        }

        private HashSet<string> GetCheckedUserIds()
        {
            var checkedUsers = new HashSet<string>();
            if (OrgTree.ItemsSource is IEnumerable<Department> roots)
                foreach (var dept in roots)
                    CollectChecked(dept, checkedUsers);
            return checkedUsers;
        }

        private void CollectChecked(Department dept, HashSet<string> checkedUsers)
        {
            foreach (var user in dept.Users)
                if (user.IsChecked)
                    checkedUsers.Add(user.User_Id);
            foreach (var child in dept.Children)
                CollectChecked(child, checkedUsers);
        }

        private void RestoreState(List<Department> roots, HashSet<string> expandedBefore, HashSet<string> checkedBefore)
        {
            foreach (var dept in roots)
                ApplyState(dept, expandedBefore, checkedBefore);
        }

        private void ApplyState(Department dept, HashSet<string> expandedBefore, HashSet<string> checkedBefore)
        {
            dept.IsExpanded = expandedBefore.Contains(dept.Dept_Id);

            foreach (var user in dept.Users)
                user.IsChecked = checkedBefore.Contains(user.User_Id);

            foreach (var child in dept.Children)
                ApplyState(child, expandedBefore, checkedBefore);
        }

        // =======================
        // 🔹 우클릭 및 메뉴 이벤트
        // =======================

        private void OrgTree_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            var treeViewItem = VisualUpwardSearch<TreeViewItem>(e.OriginalSource as DependencyObject);
            if (treeViewItem == null)
                return;

            treeViewItem.Focus();

            if (treeViewItem.DataContext is User user)
            {
                user.IsChecked = true;
                var stackPanel = FindVisualChild<StackPanel>(treeViewItem);
                if (stackPanel == null) return;
                var contextMenu = stackPanel.ContextMenu;
                if (contextMenu == null) return;

                var existingItems = contextMenu.Items
                    .OfType<MenuItem>()
                    .Where(x => x.Header != null &&
                               (x.Header.ToString().Contains("개인정보") ||
                                x.Header.ToString().Contains("비밀번호") ||
                                x.Header.ToString().Contains("채팅하기") ||
                                x.Header.ToString().Contains("원격하기")))
                    .ToList();

                foreach (var item in existingItems)
                    contextMenu.Items.Remove(item);

                if (user.User_Id == Global.CurrentUserId)
                {
                    var editInfoItem = new MenuItem { Header = "🔒 개인정보 변경", CommandParameter = user };
                    editInfoItem.Click += EditUserInfo_Click;

                    var changePasswordItem = new MenuItem { Header = "🔑 비밀번호 변경", CommandParameter = user };
                    changePasswordItem.Click += ChangePassword_Click;

                    contextMenu.Items.Add(editInfoItem);
                    contextMenu.Items.Add(changePasswordItem);
                }
                else
                {
                    // 🔹 온라인 상태일 때만 원격하기 메뉴 추가
                    if (user.IsOnline)
                    {
                        var chatWithUsersItem = new MenuItem { Header = "💬 채팅하기", CommandParameter = user };
                        chatWithUsersItem.Click += ChatWithUsers_Click;

                        var remoteRequestItem = new MenuItem { Header = "🖥️ 원격하기", CommandParameter = user };
                        remoteRequestItem.Click += RemoteRequest_Click;


                        contextMenu.Items.Add(chatWithUsersItem);
                        contextMenu.Items.Add(remoteRequestItem);
                    }
                }
            }
            else if (treeViewItem.DataContext is Department dept)
            {
                dept.IsChecked = true;
            }
        }

        private void EditUserInfo_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && item.CommandParameter is User user)
            {
                var wnd = new UserInfoEditWindow(user.User_Id)
                {
                    Owner = Window.GetWindow(this)
                };
                wnd.ShowDialog();
            }
        }

        private void ChangePassword_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && item.CommandParameter is User user)
            {
                var wnd = new ChangePasswordWindow(user.User_Id)
                {
                    Owner = Window.GetWindow(this)
                };
                wnd.ShowDialog();
            }
        }

        private async void ChatWithUsers_Click(object sender, RoutedEventArgs e)
        {
            var selectedUsers = GetCheckedUsers();
            if (selectedUsers.Count == 0 &&
                (sender as MenuItem)?.CommandParameter is User user)
            {
                selectedUsers.Add(user);
            }

            if (selectedUsers.Count == 0)
            {
                MessageBox.Show("채팅할 사용자를 선택하세요.");
                return;
            }

            try
            {
                if (Window.GetWindow(this) is not MainWindow main)
                {
                    MessageBox.Show("MainWindow를 찾을 수 없습니다.");
                    return;
                }

                string currentUserId = main.CurrentUserId;

                string CleanName(string fullName)
                {
                    if (string.IsNullOrWhiteSpace(fullName)) return fullName;
                    return fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? fullName;
                }

                var allNames = new List<string> { CleanName(Global.CurrentUserName) };
                allNames.AddRange(selectedUsers.Select(u => CleanName(u.User_Name)));
                var distinctNames = allNames.Distinct().ToList();

                string roomName;
                int maxDisplay = 4;
                if (distinctNames.Count <= maxDisplay)
                    roomName = string.Join(", ", distinctNames);
                else
                {
                    var displayNames = distinctNames.Take(maxDisplay).ToList();
                    int others = distinctNames.Count - maxDisplay;
                    roomName = $"{string.Join(", ", displayNames)} 외 {others}명";
                }

                var request = new
                {
                    RoomName = roomName,
                    UserIds = selectedUsers.Select(u => u.User_Id)
                                           .Concat(new[] { currentUserId })
                                           .Distinct()
                                           .ToList()
                };

                var res = await HttpClientHelper.PostAsync("api/chat/room", request);
                res.EnsureSuccessStatusCode();

                var resBody = await res.Content.ReadAsStringAsync();
                var obj = JsonConvert.DeserializeObject<dynamic>(resBody);
                string roomId = obj.roomId;

                var participants = new List<User>(selectedUsers);
                if (!participants.Any(u => u.User_Id == currentUserId))
                {
                    participants.Add(new User { User_Id = currentUserId, User_Name = "나" });
                }

                var _rooomNm = roomName.Split(',')
                        .Select(n => n.Trim())
                        .Where(n => n != Global.CurrentUserName)
                        .ToList();

                if (_rooomNm.Count == 0)
                    roomName = "나";
                else if (_rooomNm.Count > 3)
                    roomName = $"{string.Join(", ", _rooomNm.Take(3))} 외 {_rooomNm.Count - 3}";
                else
                    roomName = string.Join(", ", _rooomNm);

                var room = new ChatRoom
                {
                    Room_Id = roomId,
                    Room_Name = roomName,
                    Created_At = DateTime.Now,
                    Participants = participants
                };

                var connection = SignalRService.Instance.Connection;
                var userIds = participants.Select(u => u.User_Id).Distinct().ToList();
                await connection.InvokeAsync("MakeChatRoom", roomId, userIds);

                var chatWindow = new ChatWindow(room, currentUserId);
                chatWindow.Show();
                await chatWindow.JoinRoomAsync();
                main.AddChatRoom(room);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"채팅방 생성 실패: {ex.Message}");
            }
        }

        public List<User> GetCheckedUsers()
        {
            var result = new List<User>();

            void TraverseDept(Department dept)
            {
                foreach (var user in dept.Users)
                    if (user.IsChecked) result.Add(user);
                foreach (var child in dept.Children)
                    TraverseDept(child);
            }

            if (OrgTree.ItemsSource is IEnumerable<Department> roots)
            {
                foreach (var dept in roots)
                    TraverseDept(dept);
            }
            return result;
        }

        private async void NoteWithUsers_Click(object sender, RoutedEventArgs e)
        {
            var selectedUsers = GetCheckedUsers();
            if (selectedUsers.Count == 0)
            {
                if ((sender as MenuItem)?.CommandParameter is User singleUser)
                    selectedUsers.Add(singleUser);
                else if ((sender as MenuItem)?.CommandParameter is List<User> users)
                    selectedUsers.AddRange(users);
            }

            if (selectedUsers.Count == 0)
            {
                if (Window.GetWindow(this) is MainWindow mainWin)
                    await mainWin.ShowAppMessageAsync("경고", "쪽지 보낼 사용자를 선택하세요.", "warning");
                return;
            }

            var wnd = new NoteSendWindow(selectedUsers)
            {
                Owner = Window.GetWindow(this)
            };
            wnd.ShowDialog();
        }

        private void UserInfo_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as MenuItem)?.CommandParameter is User user)
            {
                var wnd = new UserInfoWindow(user.User_Id)
                {
                    Owner = Window.GetWindow(this)
                };
                wnd.ShowDialog();
            }
        }

        private async void RemoteRequest_Click(object sender, RoutedEventArgs e)
        {
            //if (sender is MenuItem item && item.CommandParameter is User targetUser)
            //{
            //    var req = new StartSessionRequest(targetUser.User_Id, Global.CurrentUserId, Global.CurrentUserName, "");
            //    var sessionId = await RemoteSignalRService.Instance.RequestControl(req);

            //    var win = new RemoteSupportWindow(
            //        agentId: targetUser.User_Id,
            //        helperId: Global.CurrentUserId,
            //        sessionId: sessionId,
            //        pin: req.Pin,
            //        isAgent: false);
            //    win.Show();
            //}

            if (sender is MenuItem item && item.CommandParameter is User targetUser)
            {
                            // ① SignalR 세션 요청
                var req = new StartSessionRequest(targetUser.User_Id, Global.CurrentUserId, Global.CurrentUserName, "");
                //var sessionId = await RemoteSignalRService.Instance.RequestControl(req);

                // ② RustDesk 서버 설정 자동 적용

                String _ip = Settings.Default.SavedConnectIp;

                RustDeskHelper.ApplyServerConfig(_ip + ":21115", _ip + ":21116");
                await Task.Delay(500); // 설정 파일 기록 대기

                             // ③ RustDesk 실행
                string rustdeskExe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rustdesk-1.4.3-x86_64.exe");
                var psi = new ProcessStartInfo
                {
                    FileName = rustdeskExe,
                    WorkingDirectory = Path.GetDirectoryName(rustdeskExe), // ✅ 핵심
                    UseShellExecute = false,
                    CreateNoWindow = false
                };
                Process.Start(psi);

                            // ④ SignalR로 상대방에게 명령 전송
                var connection = SignalRService.Instance.Connection;
                await connection.InvokeAsync("runRustDesk", targetUser.User_Id, req.Pin);

                             // ✅ 제어자도 미리 자신의 연결 시작
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"rustdesk://{targetUser.User_Id}?password={req.Pin}",
                    UseShellExecute = true
                });

                // ④ (선택) 기존 RemoteSupportWindow 유지
                /* var win = new RemoteSupportWindow(
                     agentId: targetUser.User_Id,
                     helperId: Global.CurrentUserId,
                     sessionId: sessionId,
                     pin: req.Pin,
                     isAgent: false);
                 win.Show();*/
            }
        }

        private async void RemoteReceive_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem item && item.CommandParameter is User targetUser)
            {
                try
                {
                    var req = new StartSessionRequest(
                        AgentId: Global.CurrentUserId,
                        HelperId: targetUser.User_Id,
                        HelperName: Global.CurrentUserName,
                        Pin: "");

                    var sessionId = await RemoteSignalRService.Instance.RequestControl(req);

                    MessageBox.Show($"'{targetUser.User_Name}' 님에게 원격받기 요청을 보냈습니다.",
                        "원격받기", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"원격 요청 중 오류 발생: {ex.Message}", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }
}