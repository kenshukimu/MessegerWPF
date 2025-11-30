/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : HttpClientFactory.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - Kyobo Chat Client에서 서버 API 통신을 위한 HttpClient 생성 유틸리티 클래스
 *  - 주요 기능:
 *      ① 서버 Base URL 기반 HttpClient 인스턴스 생성
 *      ② JWT 토큰(Bearer) 인증 헤더 자동 추가
 * 
 * Usage :
 *  - HttpClientFactory.Create() 호출 시
 *      → BaseAddress, Authorization 헤더가 설정된 HttpClient 반환
 * 
 * Dependencies :
 *  - System.Net.Http
 *  - Settings.Default.BaseUrl : 서버 기본 URL (환경설정 파일 기반)
 *  - Global.JwtToken : 로그인 후 발급된 JWT 토큰
 * 
 * Used by :
 *  - 모든 API 호출 로직 (예: 로그인, 쪽지 전송, 채팅방 조회 등)
 *****************************************************************************************/

using Newtonsoft.Json;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Windows;

namespace KyoboChatClient.Class
{
    /// <summary>
    /// ✅ HttpClient 팩토리 클래스 (JWT 자동 처리 포함)
    /// </summary>
    public static class HttpClientFactory
    {
        private static readonly string _baseUrl = Settings.Default.BaseUrl;

        /// <summary>
        /// HttpClient 생성 (JWT 자동 설정)
        /// </summary>
        public static HttpClient Create()
        {
            var client = new HttpClient(new AuthHandler())
            {
                BaseAddress = new Uri(_baseUrl)
            };

            return client;
        }
    }

    /// <summary>
    /// ✅ JWT 만료 자동 처리용 DelegatingHandler
    /// - 모든 요청/응답을 가로채서 401 처리
    /// </summary>
    public class AuthHandler : DelegatingHandler
    {
        public AuthHandler() : base(new HttpClientHandler()) { }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            // 🔹 JWT 토큰이 있으면 Authorization 헤더 추가
            if (!string.IsNullOrEmpty(Global.JwtToken))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue("Bearer", Global.JwtToken);
            }
            // 🔹 요청 실행
            var response = await base.SendAsync(request, cancellationToken);

            // 🔹 401 → 토큰 만료 처리
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                // 새 토큰 요청 시도
                bool refreshed = await RefreshJwtTokenAsync();

                if (refreshed)
                {
                    // 새 토큰으로 다시 시도
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue("Bearer", Global.JwtToken);

                    response = await base.SendAsync(request, cancellationToken);
                }
                else
                {
                    MessageBox.Show("세션이 만료되었습니다. 다시 로그인해주세요.", "알림");
                    // 새 토큰 발급 실패 → 로그인 화면 이동
                    //await AppDialog.Show("세션이 만료되었습니다. 다시 로그인해주세요.", "warning");
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        new LoginWindow().Show();
                        Application.Current.MainWindow.Close();
                    });
                }
            }
            return response;
        }

        /// <summary>
        /// 🔐 JWT 리프레시 토큰 요청 (예시)
        /// </summary>
        private async Task<bool> RefreshJwtTokenAsync()
        {
            try
            {
                using var client = new HttpClient { BaseAddress = new Uri(Settings.Default.BaseUrl) };

                var body = new { RefreshToken = Global.RefreshToken };
                var json = JsonConvert.SerializeObject(body);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var res = await client.PostAsync("api/auth/refresh", content);
                if (!res.IsSuccessStatusCode)
                {
                    Console.WriteLine($"[Token Refresh 실패] {res.StatusCode}");
                    return false;
                }

                var jsonResult = await res.Content.ReadAsStringAsync();
                var result = JsonConvert.DeserializeObject<JwtResponse>(jsonResult);

                Global.JwtToken = result?.AccessToken;
                Global.RefreshToken = result?.RefreshToken;

                return !string.IsNullOrEmpty(Global.JwtToken);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Token Refresh 예외] {ex.Message}");
                return false;
            }
        }


        private class JwtResponse
        {
            public string AccessToken { get; set; }
            public string RefreshToken { get; set; }
        }
    }
}