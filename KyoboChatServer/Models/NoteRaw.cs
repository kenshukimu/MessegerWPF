namespace KyoboChatServer.Models
{
    public class NoteRaw
    {
        public long NOTE_ID { get; set; }
        public string SENDER_ID { get; set; }
        public string SENDER_NAME { get; set; }
        public string RECEIVER_ID { get; set; }
        public string RECEIVER_NAMES { get; set; }    // 수신자 대표 이름
        public string RECEIVER_NAMES2 { get; set; }   // 전체 수신자 이름 리스트
        public string TITLE { get; set; }
        public string CONTENT { get; set; }           // 암호화된 텍스트
        public string ATTACH_PATH { get; set; }       // 파일 경로
        public DateTime? SENT_AT { get; set; }
        public string KEY { get; set; }               // RSA로 암호화된 AES Key/IV
        public string IS_READ { get; set; }           // 'Y' / 'N'
        public DateTime? READ_AT { get; set; }

        // 📎 첨부파일 존재 여부
        public string HAS_FILE { get; set; }          // 'Y' / 'N'

        // ⭐ 수신자(받은 쪽지) 기준 즐겨찾기
        public string IS_FAVORITE { get; set; }       // 'Y' / 'N'
        public DateTime? FAVORITE_AT { get; set; }

        // ⭐ 발신자(보낸 쪽지) 기준 즐겨찾기
        public string SENDER_FAVORITE { get; set; }   // 'Y' / 'N'
        public DateTime? SENDER_FAVORITE_AT { get; set; }

        // ✅ 변환용 속성
        public bool IsFavorite => IS_FAVORITE == "Y";
        public bool IsSenderFavorite => SENDER_FAVORITE == "Y";
        public bool HasAttachment => HAS_FILE == "Y";
    }
}
