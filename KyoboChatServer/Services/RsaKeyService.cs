/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : RsaKeyService.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 서버에서 RSA 공개키 및 개인키를 관리하는 서비스 클래스
 *  - 주요 기능:
 *      ① RSA 공개키/개인키 PEM 파일 로드 및 RSA 객체 초기화
 *      ② 공개키 제공 (클라이언트 측 AES 세션키 암호화용)
 *      ③ 개인키 제공 (서버 측 AES 세션키 복호화용)
 * 
 * Security :
 *  - Keys 폴더 내 PEM 파일 사용:
 *      • private_key.pem : 서버 복호화용 개인키 (절대 외부 배포 금지)
 *      • public_key.pem  : 클라이언트 암호화용 공개키 (배포 가능)
 *  - RSA Key Size : 2048bit 이상 권장
 *  - PEM 파일 접근권한 제한 필요 (운영환경 보안 필수)
 * 
 * Dependencies :
 *  - System.Security.Cryptography (RSA)
 *  - Keys/private_key.pem, Keys/public_key.pem
 * 
 * Used by :
 *  - ChatService (메시지 AES 키 암호화/복호화)
 *  - NoteService (쪽지 AES 키 암호화/복호화)
 *  - AuthController, LicenseValidator 등 RSA 기반 검증 서비스
 *****************************************************************************************/

using System.Security.Cryptography;

namespace KyoboChatServer.Services
{
    /// <summary>
    /// ✅ RSA 키 관리 서비스
    /// - 서버에서 RSA 키를 로드하고 공개키/개인키를 안전하게 제공
    /// </summary>
    public class RsaKeyService
    {
        /// <summary>
        /// 서버 내부 복호화용 개인키 인스턴스
        /// </summary>
        public RSA RsaPrivate { get; }

        /// <summary>
        /// 클라이언트 암호화용 공개키 인스턴스
        /// </summary>
        public RSA RsaPublic { get; }

        // ✅ 생성자
        public RsaKeyService()
        {
            // 🔑 PEM 파일 경로 (운영 시 안전한 권한 관리 필요)
            var privatePem = File.ReadAllText("Keys/private_key.pem");
            var publicPem = File.ReadAllText("Keys/public_key.pem");

            // RSA 객체 초기화
            RsaPrivate = RSA.Create();
            RsaPrivate.ImportFromPem(privatePem);

            RsaPublic = RSA.Create();
            RsaPublic.ImportFromPem(publicPem);
        }

        /**********************************************
         * 🔓 공개키 반환 (클라이언트 배포용)
         * - AES 세션키 암호화 시 사용
         **********************************************/
        public RSAParameters GetPublicKey() => RsaPublic.ExportParameters(false);

        /**********************************************
         * 🔐 개인키 반환 (서버 복호화용)
         * - AES 세션키 복호화 시 사용
         **********************************************/
        public RSAParameters GetPrivateKey() => RsaPrivate.ExportParameters(true);
    }
}