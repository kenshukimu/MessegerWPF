/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : LicenseValidator.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 서버의 라이선스 파일(`license.txt`) 및 공개키(`public_key.pem`)를 검증하는 헬퍼 클래스
 *  - JWT 유사 구조의 3단 구성(Header.Payload.Signature)을 사용하며 RSA-SHA256 기반 서명 검증 수행
 *  - 주요 기능:
 *      ① 라이선스 파일 및 공개키 파일 존재 여부 확인
 *      ② RSA 공개키로 서명 검증
 *      ③ Payload(JSON) 디코드 및 유효 기간 검증
 * 
 * License Structure :
 *      license.txt = {Header}.{Payload}.{Signature}
 *      Header  : 라이선스 메타데이터 (Base64Url 인코딩)
 *      Payload : JSON (App, Start, End, MaxUsers, Edition, Nonce)
 *      Signature : RSA-SHA256 서명 (Base64Url 인코딩)
 * 
 * Dependencies :
 *  - System.Security.Cryptography (RSA)
 *  - System.Text.Json (Payload 파싱)
 *  - Keys/license.txt, Keys/public_key.pem
 * 
 * Used by :
 *  - HealthController (GET /api/health/GetLicense)
 *****************************************************************************************/

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using static Dapper.SqlMapper;

namespace KyoboChatServer.Helper
{
    /// <summary>
    /// ✅ 라이선스 Payload 데이터 모델
    /// - 라이선스 파일 내 JSON 데이터 구조 정의
    /// </summary>
    public sealed class LicensePayload
    {
        public string App { get; set; }        // 애플리케이션 이름
        public string Start { get; set; }      // 유효 시작일 (yyyy-MM-dd)
        public string End { get; set; }        // 유효 종료일 (yyyy-MM-dd)
        public int MaxUsers { get; set; }      // 허용 사용자 수
        public string Edition { get; set; }    // 에디션 (예: Standard, Enterprise)
        public string Nonce { get; set; }      // 고유 식별값 (무결성 검증용)
    }

    /// <summary>
    /// ✅ 라이선스 유효성 검증 헬퍼 클래스
    /// - RSA 공개키 서명 검증 + 기간 유효성 체크 수행
    /// </summary>
    public static class LicenseValidator
    {
        // 🔒 Keys 폴더 경로 (라이선스/공개키 저장 위치)
        private static readonly string KeysDir = Path.Combine(AppContext.BaseDirectory, "Keys");
        private static readonly string LicensePath = Path.Combine(KeysDir, "license.txt");
        private static readonly string PublicKeyPath = Path.Combine(KeysDir, "public_key.pem");


        /**********************************************
         * 🧾 라이선스 검증
         * - 파일 존재 여부 → RSA 서명 검증 → Payload 파싱 → 기간 검증
         **********************************************/
        public static (bool IsValid, string Reason, LicensePayload? Payload) Validate()
        {
            try
            {
                // 1️⃣ 파일 존재 여부 확인
                if (!File.Exists(LicensePath))
                    return (false, "Keys/license.txt 파일 없음", null);

                if (!File.Exists(PublicKeyPath))
                    return (false, "Keys/public_key.pem 파일 없음", null);

                // 2️⃣ 라이선스 파일 읽기
                string license = File.ReadAllText(LicensePath).Trim();
                var parts = license.Split('.');
                if (parts.Length != 3)
                    return (false, "잘못된 라이선스 포맷", null);

                string header = parts[0];
                string payloadEncoded = parts[1];
                string signatureEncoded = parts[2];
                string signingInput = $"{header}.{payloadEncoded}";
                byte[] sigBytes = B64UrlDecode(signatureEncoded);

                // 3️⃣ RSA 공개키 로드
                string pubKeyPem = File.ReadAllText(PublicKeyPath);
                using var rsa = RSA.Create();
                rsa.ImportFromPem(pubKeyPem); // PKCS#8 PEM 공개키 지원

                // 4️⃣ 서명 검증 (SHA256 + PKCS#1 v1.5)
                bool ok = rsa.VerifyData(
                    Encoding.UTF8.GetBytes(signingInput),
                    sigBytes,
                    HashAlgorithmName.SHA256,
                    RSASignaturePadding.Pkcs1);

                if (!ok)
                    return (false, "서명 검증 실패", null);

                // 5️⃣ Payload 디코드 및 역직렬화
                var payloadJson = Encoding.UTF8.GetString(B64UrlDecode(payloadEncoded));
                var payload = JsonSerializer.Deserialize<LicensePayload>(payloadJson);
                if (payload == null)
                    return (false, "payload 파싱 실패", null);

                // 6️⃣ 기간 검증
                DateTime now = DateTime.UtcNow;
                DateTime start = DateTime.ParseExact(payload.Start, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                DateTime end = DateTime.ParseExact(payload.End, "yyyy-MM-dd", CultureInfo.InvariantCulture);

                int maxUser = payload.MaxUsers;
                AppSettingsHelper.UpdateMaxUsers(maxUser);

                if (start > now)
                    return (false, "라이선스 시작 전", payload);

                if (end < now)
                    return (false, "라이선스 만료됨", payload);

                return (true, "OK", payload);
            }
            catch (Exception ex)
            {
                // 예외 발생 시 상세 원인 반환
                return (false, $"예외 발생: {ex.Message}", null);
            }
        }

        /// <summary>
        /// Base64Url 디코딩 (RFC 7515 표준 준수)
        /// </summary>
        private static byte[] B64UrlDecode(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }
    }
}