/*****************************************************************************************
 * Company : ZTO Systems
 * Author  : 김현수
 * File    : AuthController.cs
 * Created : 2025-10-04
 * 
 * Description :
 *  - 사용자 인증(Authentication)과 JWT 토큰 발급을 담당하는 API 컨트롤러
 *  - 주요 기능:
 *      ① 사용자 로그인 (UserService 기반 인증)
 *      ② RSA 공개키 제공 (클라이언트 암호화용)
 *      ③ JWT(Json Web Token) 생성 및 반환
 * 
 * Dependencies :
 *  - UserService : 사용자 계정 정보 검증 (DB 조회)
 *  - RsaKeyService : RSA 공개키/개인키 관리
 *  - IConfiguration : JWT 환경설정 값 (Issuer, Audience, Key 등)
 *****************************************************************************************/

using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace KyoboChatServer.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly IConfiguration _config;        // JWT 환경설정 주입
        private readonly UserService _userService;      // 사용자 인증 서비스
        private readonly RsaKeyService _rsaKeyService;  // RSA 공개키 관리 서비스

        // ✅ 생성자 (DI)
        public AuthController(IConfiguration config, UserService userService, RsaKeyService rsaKeyService)
        {
            _config = config;
            _userService = userService;
            _rsaKeyService = rsaKeyService;
        }

        /**********************************************
         * 로그인 API
         * - 사용자 ID/비밀번호 검증
         * - 성공 시 JWT 토큰 발급
         **********************************************/
        [HttpPost("login")]
        [AllowAnonymous]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            // DB에서 사용자 검증
            var user = await _userService.LoginAsync(request.UserId, request.Password);
            if (user == null)
                return NotFound();

            // JWT 토큰 발급 (기본 Role: User)
            var token = GenerateJwtToken(user.User_Id, user.User_Name, "User");
            var refreshToken = Guid.NewGuid().ToString("N");

            // 4️⃣ Refresh Token DB 저장
            var expiresAt = DateTime.UtcNow.AddDays(14); // 2주 유효
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers["User-Agent"].ToString();

            await _userService.SaveRefreshTokenAsync(user.User_Id, refreshToken, expiresAt, ip, userAgent);

            // ✅ 사용자 정보와 토큰 반환
            return Ok(new
            {
                token,
                refreshToken,
                userId = user.User_Id,
                userName = user.User_Name
            });
        }

        /// <summary>
        /// 🔄 Refresh Token으로 Access Token 재발급
        /// </summary>
        [HttpPost("refresh")]
        [AllowAnonymous]
        public async Task<IActionResult> Refresh([FromBody] RefreshRequest request)
        {
            if (string.IsNullOrEmpty(request.RefreshToken))
                return BadRequest("RefreshToken이 필요합니다.");

            // . Refresh Token 검증 (DB 조회)
            var userId = await _userService.ValidateRefreshTokenAsync(request.RefreshToken);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized("유효하지 않거나 만료된 RefreshToken입니다.");

            // 2️. 유저 정보 조회
            var users = await _userService.GetUsersAsync(userId);
            var user = users.FirstOrDefault();                    // 단일 유저만 추출
            if (user == null)
                return Unauthorized("유저를 찾을 수 없습니다.");

            // 3️. 새 Access Token 발급
            var newAccessToken = GenerateJwtToken(user.User_Id, user.User_Name, "User");

            // 4️. Refresh Token 재발급 정책
            // - 재사용하거나 (보안 낮음)
            // - 새로 발급 후 DB 업데이트 (보안 강화)
            // 여기서는 새로 발급하는 버전 예시
            var newRefreshToken = Guid.NewGuid().ToString("N");
            var expiresAt = DateTime.UtcNow.AddDays(14);
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers["User-Agent"].ToString();

            // 기존 RefreshToken 폐기
            await _userService.RevokeTokenAsync(request.RefreshToken);
            // 새 토큰 저장
            await _userService.SaveRefreshTokenAsync(user.User_Id, newRefreshToken, expiresAt, ip, userAgent);

            // 5️. 반환
            return Ok(new JwtResponse
            {
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken
            });
        }

        private class JwtResponse
        {
            public string AccessToken { get; set; }
            public string RefreshToken { get; set; }
        }

        /**********************************************
         * RSA 공개키 조회 API
         * - 클라이언트가 비밀번호를 암호화할 때 사용
         **********************************************/
        [HttpGet("publickey")]
        public IActionResult GetPublicKey()
        {
            var key = _rsaKeyService.GetPublicKey();
            return Ok(new
            {
                Modulus = Convert.ToBase64String(key.Modulus),   // 공개키 모듈러스
                Exponent = Convert.ToBase64String(key.Exponent)  // 공개키 지수
            });
        }

        /**********************************************
         * JWT 토큰 생성 함수
         * - 사용자 정보 및 Role 기반 Claims 생성
         * - 대칭키(HMAC-SHA256) 방식 서명
         **********************************************/
        private string GenerateJwtToken(string userId, string userName, string role)
        {
            var jwtSettings = _config.GetSection("Jwt");

            // ✅ 토큰 클레임 정의
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, userId),      // 사용자 ID
                new Claim(ClaimTypes.Role, role),                    // 역할(Role)
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()), // 고유 식별자
                new Claim(ClaimTypes.Name, userName)                 // 사용자 이름
            };

            // ✅ 대칭키 생성
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            // ✅ JWT 구성 및 서명
            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: jwtSettings["Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddHours(12), // 24시간 유효
                signingCredentials: creds
            );

            // ✅ JWT 문자열 반환
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    /**********************************************
     * 로그인 요청 DTO
     **********************************************/
    public class LoginRequest
    {
        public string UserId { get; set; }    // 사용자 ID
        public string Password { get; set; }  // 비밀번호
    }
}
