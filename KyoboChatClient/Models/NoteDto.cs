using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace KyoboChatClient.Models
{
    public class NoteDto : INotifyPropertyChanged
    {
        private bool _isRead;
        private bool _isFavorite;         // 수신자별 즐겨찾기 (받은 쪽지)
        private bool _isSenderFavorite;   // 발신자 즐겨찾기 (보낸 쪽지)
        private string _title;
        private string _content;
        private string _attachmentPath;

        public long Note_Id { get; set; }
        public string SenderId { get; set; }
        public string ReceiverId { get; set; }
        public DateTime SentAt { get; set; }

        // ✅ 첨부 경로
        public string AttachmentPath
        {
            get => _attachmentPath;
            set
            {
                if (_attachmentPath != value)
                {
                    _attachmentPath = value;
                    OnPropertyChanged();
                    OnPropertyChanged(nameof(HasAttachment));
                    OnPropertyChanged(nameof(Attachments));
                }
            }
        }

        // ✅ 읽음 여부
        public bool IsRead
        {
            get => _isRead;
            set
            {
                if (_isRead != value)
                {
                    _isRead = value;
                    OnPropertyChanged();
                }
            }
        }

        public string Title
        {
            get => _title;
            set
            {
                if (_title != value)
                {
                    _title = value;
                    OnPropertyChanged();
                }
            }
        }

        public string Content
        {
            get => _content;
            set
            {
                if (_content != value)
                {
                    _content = value;
                    OnPropertyChanged();
                }
            }
        }

        // ✅ [받은 쪽지용] 즐겨찾기 (수신자 기준)
        public bool IsFavorite
        {
            get => _isFavorite;
            set
            {
                if (_isFavorite != value)
                {
                    _isFavorite = value;
                    OnPropertyChanged();
                }
            }
        }

        // ✅ [보낸 쪽지용] 발신자 즐겨찾기
        public bool IsSenderFavorite
        {
            get => _isSenderFavorite;
            set
            {
                if (_isSenderFavorite != value)
                {
                    _isSenderFavorite = value;
                    OnPropertyChanged();
                }
            }
        }

        // UI 표시용 (첨부 여러개)
        public List<string> Attachments
        {
            get
            {
                if (string.IsNullOrWhiteSpace(AttachmentPath)) return new List<string>();
                return AttachmentPath.Split(';').ToList();
            }
        }

        // ✅ 아이콘 표시용
        public bool HasAttachment => !string.IsNullOrWhiteSpace(AttachmentPath);

        // 사용자명 표시용
        public string SenderName { get; set; }
        public string ReceiverName { get; set; }

        // INotifyPropertyChanged 구현
        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public string ShortTitle
        {
            get
            {
                if (string.IsNullOrEmpty(Title))
                    return string.Empty;

                // 한글 포함 전체 문자열 기준으로 20자까지만 표시
                if (Title.Length > 20)
                    return Title.Substring(0, 20) + "…";
                else
                    return Title;
            }
        }
    }
}
