using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace KyoboChatClient.Helper
{
    public static class CryptoHelper
    {
        // 암호화 (문자열 → Base64)
        public static string Encrypt(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return string.Empty;

            byte[] data = Encoding.UTF8.GetBytes(plainText);
            byte[] encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
            return Convert.ToBase64String(encrypted);
        }

        // 복호화 (Base64 → 문자열)
        public static string Decrypt(string cipherText)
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
                return string.Empty; // 잘못된 값일 경우
            }
        }
        // AES 암호화
        public static string EncryptMessage(string plainText, byte[] aesKey, byte[] iv)
        {
            using var aes = Aes.Create();
            aes.Key = aesKey;
            aes.IV = iv;
            using var encryptor = aes.CreateEncryptor(aes.Key, aes.IV);
            using var ms = new MemoryStream();
            using var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write);
            using (var sw = new StreamWriter(cs))
            {
                sw.Write(plainText);
            }
            return Convert.ToBase64String(ms.ToArray());
        }

        // RSA로 AES Key 암호화
        public static byte[] EncryptSessionKey(byte[] aesKey, RSAParameters rsaPublicKey)
        {
            using var rsa = RSA.Create();
            rsa.ImportParameters(rsaPublicKey);
            return rsa.Encrypt(aesKey, RSAEncryptionPadding.OaepSHA256);
        }

        // AES 복호화
        public static string DecryptMessage(string cipherText, byte[] aesKey, byte[] iv)
        {
            using var aes = Aes.Create();
            aes.Key = aesKey;
            aes.IV = iv;

            using var decryptor = aes.CreateDecryptor(aes.Key, aes.IV);
            var cipherBytes = Convert.FromBase64String(cipherText);

            using var ms = new MemoryStream(cipherBytes);
            using var cs = new CryptoStream(ms, decryptor, CryptoStreamMode.Read);
            using var sr = new StreamReader(cs);
            return sr.ReadToEnd(); // 👉 평문 메시지 복원
        }

        // RSA 개인키로 AES 세션키 복호화
        public static byte[] DecryptSessionKey(byte[] encryptedAesKey, RSAParameters rsaPrivateKey)
        {
            using var rsa = RSA.Create();
            rsa.ImportParameters(rsaPrivateKey);
            return rsa.Decrypt(encryptedAesKey, RSAEncryptionPadding.OaepSHA256);
        }
    }
}
