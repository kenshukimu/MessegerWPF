/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : CryptoHelper.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 클라이언트 로컬 저장 및 통신 구간 암호화를 위한 보안 유틸리티 클래스
 *  - 주요 기능:
 *      ① 로컬 암호화 (DPAPI 기반) : 사용자 PC 환경에 종속된 안전한 저장
 *      ② 메시지 암복호화 (AES-256 + RSA 하이브리드)
 *      ③ SHA-256 해시 생성 (비밀번호/무결성 검증용)
 * 
 * Encryption Summary :
 *  - Local Protect : DPAPI (Windows 전용, 사용자별 암호화)
 *  - Message Encrypt : AES-256 CBC 모드 + PKCS7 패딩
 *  - Key Exchange : RSA 공개키/개인키 기반 AES 키/IV 암복호화
 * 
 * Dependencies :
 *  - System.Security.Cryptography
 *  - System.IO, System.Text
 * 
 * Used by :
 *  - KyoboChatClient (로그인 정보 저장, 서버 통신 암호화)
 *****************************************************************************************/

using System.Security.Cryptography;
using System.Text;

namespace KyoboChatClient.Helper
{
    /// <summary>
    /// ✅ 암호화/복호화 헬퍼 클래스
    /// - DPAPI, AES, RSA, SHA256 기반 암호 유틸리티
    /// </summary>
    public static class CryptoHelper
    {
        /* ============================================================================
         *  1) 로컬 데이터 암호화 (DPAPI)
         *  - Windows 사용자 프로필에 종속된 암호화 방식
         *  - 로그인 세션 또는 민감정보(토큰, 설정값 등) 저장에 사용
         * ============================================================================ */

        /// <summary>
        /// 평문 문자열을 현재 사용자 범위에서 DPAPI로 암호화 (Base64 반환)
        /// </summary>
        public static string ProtectLocal(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;

            byte[] data = Encoding.UTF8.GetBytes(plainText);
            byte[] encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }

        /// <summary>
        /// DPAPI 암호문(Base64)을 복호화하여 평문으로 반환
        /// </summary>
        public static string UnprotectLocal(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) return string.Empty;

            try
            {
                byte[] data = Convert.FromBase64String(cipherText);
                byte[] decrypted = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }
            catch
            {
                return string.Empty;
            }
        }

        /* ============================================================================
         *  2) 메시지 송수신 암호화 (AES + RSA 하이브리드)
         *  - AES : 대칭키 기반 본문 암호화 (고속)
         *  - RSA : 비대칭키 기반 AES 키 및 IV 암호화 (키 교환 보안)
         * ============================================================================ */

        /// <summary>
        /// 새로운 AES-256 키/IV를 생성하고, 입력된 평문을 암호화
        /// </summary>
        public static (string CipherText, byte[] Key, byte[] IV) EncryptWithNewKey(string plainText)
        {
            using var aes = Aes.Create();
            aes.KeySize = 256;
            aes.GenerateKey();
            aes.GenerateIV();

            string cipherText = EncryptMessage(plainText, aes.Key, aes.IV);
            return (cipherText, aes.Key, aes.IV);
        }

        /// <summary>
        /// AES CBC 모드로 문자열 암호화 (내부 전용)
        /// </summary>
        private static string EncryptMessage(string plainText, byte[] aesKey, byte[] iv)
        {
            using var aes = Aes.Create();
            aes.Key = aesKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var encryptor = aes.CreateEncryptor();
            using var ms = new MemoryStream();
            using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
            using (var sw = new StreamWriter(cs))
            {
                sw.Write(plainText);
            }
            return Convert.ToBase64String(ms.ToArray());
        }

        /// <summary>
        /// AES CBC 모드로 암호문(Base64)을 복호화하여 평문 문자열 반환
        /// </summary>
        public static string DecryptMessage(string cipherText, byte[] aesKey, byte[] iv)
        {
            var cipherBytes = Convert.FromBase64String(cipherText);

            using var aes = Aes.Create();
            aes.Key = aesKey;
            aes.IV = iv;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            using var ms = new MemoryStream(cipherBytes);
            using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
            using var sr = new StreamReader(cs);
            return sr.ReadToEnd();
        }

        /// <summary>
        /// RSA 공개키로 AES 키 및 IV를 암호화 (서버 전송용)
        /// </summary>
        public static byte[] EncryptKeyAndIV(byte[] aesKey, byte[] iv, RSAParameters publicKey)
        {
            using var rsa = RSA.Create();
            rsa.ImportParameters(publicKey);

            byte[] combined = aesKey.Concat(iv).ToArray();
            return rsa.Encrypt(combined, RSAEncryptionPadding.OaepSHA256);
        }

        /// <summary>
        /// RSA 개인키로 AES 키 및 IV를 복호화 (서버 수신용)
        /// </summary>
        public static (byte[] Key, byte[] IV) DecryptKeyAndIV(byte[] encrypted, RSAParameters privateKey)
        {
            using var rsa = RSA.Create();
            rsa.ImportParameters(privateKey);

            var combined = rsa.Decrypt(encrypted, RSAEncryptionPadding.OaepSHA256);
            byte[] key = combined.Take(32).ToArray();   // AES-256 Key (32 bytes)
            byte[] iv = combined.Skip(32).Take(16).ToArray(); // AES IV (16 bytes)
            return (key, iv);
        }

        /* ============================================================================
         *  3) 해시 (SHA-256)
         *  - 문자열을 고정 길이(256bit) 해시로 변환
         *  - 비밀번호, 무결성 검증 등에 사용
         * ============================================================================ */

        /// <summary>
        /// 입력 문자열을 SHA-256 해시로 변환 (소문자 HEX 문자열 반환)
        /// </summary>
        public static string ToSha256Hash(string input)
        {
            using var sha256 = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(input);
            var hashBytes = sha256.ComputeHash(bytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
        }
    }
}