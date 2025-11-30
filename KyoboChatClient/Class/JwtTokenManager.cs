/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : JwtTokenManager.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 클라이언트 애플리케이션에서 JWT 토큰을 관리하는 정적 헬퍼 클래스
 *  - 주요 기능:
 *      ① 로그인 성공 시 토큰 저장(SetToken)
 *      ② 로그아웃 또는 만료 시 토큰 제거(ClearToken)
 *      ③ 토큰 존재 여부 확인(HasToken)
 * 
 * Usage :
 *  - 로그인 시 : JwtTokenManager.SetToken(token)
 *  - 요청 시 : HttpClientFactory.Create() → Authorization 헤더 자동 추가
 *  - 로그아웃 시 : JwtTokenManager.ClearToken()
 * 
 * Dependencies :
 *  - 없음 (단순 메모리 기반 관리)
 * 
 * Used by :
 *  - HttpClientFactory (API 호출 시 JWT 헤더 포함)
 *  - 로그인 / 로그아웃 UI 로직
 *****************************************************************************************/

namespace KyoboChatClient.Class
{
    /// <summary>
    /// ✅ JWT 토큰 관리 클래스
    /// - 로그인 후 발급된 JWT 토큰을 클라이언트 메모리에 저장/제거/검증
    /// </summary>
    public static class JwtTokenManager
    {
        /// <summary>
        /// 현재 로그인 세션의 JWT 토큰 (메모리 보관)
        /// </summary>
        public static string Token { get; private set; }

        /**********************************************
         * 🔐 토큰 저장
         * - 로그인 성공 시 서버로부터 받은 JWT 저장
         **********************************************/
        public static void SetToken(string token)
        {
            Token = token;
        }

        /**********************************************
         * 🚫 토큰 초기화
         * - 로그아웃 또는 만료 시 호출
         **********************************************/
        public static void ClearToken()
        {
            Token = null;
        }

        /**********************************************
         * ✅ 토큰 존재 여부 확인
         **********************************************/
        public static bool HasToken => !string.IsNullOrEmpty(Token);
    }
}