/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : ProgressableStreamContent.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - HttpClient를 통한 파일 업로드 시 진행률(Progress)을 실시간으로 보고하기 위한 HttpContent 확장 클래스
 *  - 주요 기능:
 *      ① Stream을 버퍼 단위로 전송하면서 누적 업로드 바이트 수 계산
 *      ② 업로드 진행 상황을 콜백(Action<long>)으로 외부에 전달
 * 
 * Usage :
 *  var content = new ProgressableStreamContent(fileStream, 4096, uploaded => {
 *      Console.WriteLine($"{uploaded}/{totalBytes}");
 *  }, totalBytes);
 * 
 * Dependencies :
 *  - System.Net.Http
 *  - System.IO
 * 
 * Used by :
 *  - KyoboChatClient (파일 업로드 시 진행률 표시 UI)
 *****************************************************************************************/

using System.IO;
using System.Net;
using System.Net.Http;

namespace KyoboChatClient.Class
{
    /// <summary>
    /// ✅ 업로드 진행률을 추적할 수 있는 HttpContent 구현체
    /// - 파일 스트림을 버퍼 단위로 전송하며, 전송된 바이트 수를 콜백으로 알림
    /// </summary>
    public class ProgressableStreamContent : HttpContent
    {
        private const int DefaultBufferSize = 4096; // 기본 버퍼 크기 (4KB)
        private readonly Stream _content;           // 전송할 원본 Stream
        private readonly int _bufferSize;           // 버퍼 크기
        private readonly Action<long> _progress;    // 진행률 콜백 (누적 바이트)
        private readonly long _totalBytes;          // 총 파일 크기
        private long _uploaded;                     // 현재까지 업로드된 바이트 수

        /// <summary>
        /// 생성자
        /// </summary>
        /// <param name="content">전송할 Stream (ex: FileStream)</param>
        /// <param name="bufferSize">버퍼 크기 (기본 4096)</param>
        /// <param name="progress">업로드 진행률 콜백 (누적 전송 바이트)</param>
        /// <param name="totalBytes">전체 업로드할 바이트 수</param>
        public ProgressableStreamContent(Stream content, int bufferSize, Action<long> progress, long totalBytes)
        {
            _content = content ?? throw new ArgumentNullException(nameof(content));
            _bufferSize = bufferSize <= 0 ? DefaultBufferSize : bufferSize;
            _progress = progress;
            _totalBytes = totalBytes;
            _uploaded = 0;
        }

        /**********************************************
         * 🚀 업로드 스트림 직렬화
         * -----------------------------------------------------------
         * - 파일 스트림을 버퍼 단위로 읽어 Http 전송 Stream에 기록
         * - 매번 Write 후 _uploaded 증가 및 진행률 콜백 호출
         **********************************************/
        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
        {
            var buffer = new byte[_bufferSize];
            int bytesRead;

            while ((bytesRead = await _content.ReadAsync(buffer, 0, buffer.Length)) > 0)
            {
                await stream.WriteAsync(buffer, 0, bytesRead);
                _uploaded += bytesRead;
                _progress?.Invoke(_uploaded);
            }
        }

        /**********************************************
         * 📏 총 전송 길이 계산
         * - HttpContent 길이를 미리 알려줌
         **********************************************/
        protected override bool TryComputeLength(out long length)
        {
            length = _totalBytes;
            return true;
        }

        /**********************************************
         * 🧹 리소스 해제
         **********************************************/
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _content?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}