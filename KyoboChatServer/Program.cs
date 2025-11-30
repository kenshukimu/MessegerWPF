using KyoboChatServer.Data;
using KyoboChatServer.Hubs;
using KyoboChatServer.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Sockets;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;

var builder = WebApplication.CreateBuilder(args);

// ✅ [1] TNS_ADMIN 환경변수 등록 (Oracle.ManagedDataAccess.Core에서 필수)
var tnsAdminPath = builder.Configuration["OracleConfiguration:TnsAdmin"];
if (!string.IsNullOrEmpty(tnsAdminPath))
{
    Environment.SetEnvironmentVariable("TNS_ADMIN", tnsAdminPath);
    // ✅ Oracle 인코딩 강제 세팅
    Environment.SetEnvironmentVariable("NLS_LANG", "AMERICAN_AMERICA.US7ASCII", EnvironmentVariableTarget.Process);
    Console.WriteLine($"[Oracle] TNS_ADMIN set to: {tnsAdminPath}");
}
else
{
    Console.WriteLine("[Oracle] ⚠️ TNS_ADMIN not found in configuration.");
}

// ✅ ① TCP_NODELAY 전역 설정 (서비스 등록 단계에서)
builder.Services.Configure<SocketTransportOptions>(opt => opt.NoDelay = true);

//// ✅ 1. Kestrel 포트/IP 설정 — 모든 네트워크 인터페이스 허용 (IP 바뀌어도 자동 반영)
//builder.WebHost.ConfigureKestrel(options =>
//{
//    options.ListenAnyIP(5000); // HTTP
//    //poptions.ListenAnyIP(5001, listenOptions => listenOptions.UseHttps()); // HTTPS
//    //options.ListenAnyIP(5001, listenOptions =>
//    //{
//    //    // 여기서 인증서 경로와 비밀번호를 지정
//    //    listenOptions.UseHttps("C:\\Certs\\msn.korcham.net.pfx", "비밀번호");
//    //});
//});

//// ✅ 2. 호스트 제한 해제 (로컬 IP, 외부 IP 모두 접근 허용)
//builder.WebHost.UseUrls("http://0.0.0.0:5000", "https://0.0.0.0:5001");
//builder.Configuration["AllowedHosts"] = "*";

// ================================
// ✅ Kestrel 안정형 통합 설정
// ================================
// ✅ ② Kestrel 포트/리밋 설정
builder.WebHost.ConfigureKestrel(options =>
{
    // (1) 파일 업로드 크기 확장
    options.Limits.MaxRequestBodySize = 64 * 1024 * 1024; // 64MB

    // (2) KeepAlive 최적화
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(10); // 기본 2분 → 10초로 축소
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);

    // (3) 포트 리슨
    options.ListenAnyIP(5000);

    // (선택) HTTPS 설정 (필요 시 활성화)
    /*
    options.ListenAnyIP(5001, listenOptions =>
    {
        listenOptions.UseHttps("C:\\Certs\\msn.korcham.net.pfx", "비밀번호");
    });
    */
});

// ✅ 호스트 제한 해제 (로컬/외부 접근 모두 허용)
builder.Configuration["AllowedHosts"] = "*";

/*
   SignalR은 기본적으로 20초 단위로 keep-alive를 보내고,
    30초 동안 응답이 없으면 “연결 해제”로 판단
*/
builder.Services.AddSignalR(options =>
{
    options.KeepAliveInterval = TimeSpan.FromSeconds(15);   // 서버 → 클라이언트 ping 주기
    options.ClientTimeoutInterval = TimeSpan.FromSeconds(45); // 45초 동안 응답 없으면 끊김
    options.MaximumReceiveMessageSize = 32 * 1024 * 1024;   // (필요 시)
});

// ===============================
// ✅ 1. SignalR 허용 메시지 크기 확장 설정 (중복 선언 허용됨)
// ===============================
builder.Services.AddSignalR(options =>
{
    // 기본값은 32 * 1024 bytes (32KB)
    // 아래처럼 늘려주면 프레임 전송 시 연결 끊김이 사라짐
    options.MaximumReceiveMessageSize = 32 * 1024 * 1024; // 32MB
});

// (선택) Kestrel Body Size도 늘리기 (명시적 재확인)
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 64 * 1024 * 1024; // 64MB
});

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = null;
        options.JsonSerializerOptions.DictionaryKeyPolicy = null;
        options.JsonSerializerOptions.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        options.JsonSerializerOptions.WriteIndented = true;
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ===============================
// ✅ DI 서비스 등록
// ===============================
builder.Services.AddSingleton<OracleDapperContext>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<ChatService>();
builder.Services.AddScoped<NoticeService>();
builder.Services.AddScoped<FileService>();
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<NoteService>();
builder.Services.AddScoped<CommonService>();
builder.Services.AddSingleton<ConnectionMapping>();
builder.Services.AddSingleton<RsaKeyService>();
builder.Services.AddSignalR();
builder.Services.AddHostedService<MessageCheckService>();


// ✅ 3. JWT 설정
var jwtSettings = builder.Configuration.GetSection("Jwt");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings["Issuer"],
            ValidAudience = jwtSettings["Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSettings["Key"])
            ),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    });

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// ✅ Admin API Key 미들웨어
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value;
    if (path.StartsWith("/api/admin"))
    {
        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        var expectedKey = config["AdminApi:Key"];

        if (!context.Request.Headers.TryGetValue("X-API-KEY", out var apiKey) ||
            apiKey != expectedKey)
        {
            context.Response.StatusCode = 401;
            await context.Response.WriteAsync("Invalid or missing API Key");
            return;
        }
    }
    await next();
});

//HTTPS 활성화시 사용
//app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<ChatHub>("/chatHub");
//app.MapHub<RemoteHub>("/remoteHub");

// ✅ 5. 서버 최초 실행 시 한 번만 연결 초기화
using (var scope = app.Services.CreateScope())
{
    var mapping = scope.ServiceProvider.GetRequiredService<ConnectionMapping>();
    mapping.Clear();
    Console.WriteLine("[Server] ConnectionMapping cleared on application startup.");
}

// ✅ 서버 종료 이벤트: 서버가 내려갈 때 모든 클라이언트에 알림
//var lifetime = app.Lifetime;

//lifetime.ApplicationStopping.Register(async () =>
//{
//    try
//    {
//        using var scope = app.Services.CreateScope();
//        var mapping = scope.ServiceProvider.GetRequiredService<ConnectionMapping>();
//        var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<ChatHub>>();

//        var allConnections = mapping.GetAll().Keys.ToList();
//        Console.WriteLine($"[Server] ApplicationStopping → 연결된 클라이언트 {allConnections.Count}명에게 종료 알림");

//        foreach (var connId in allConnections)
//        {
//            await hubContext.Clients.Client(connId).SendAsync("ServerShutdown", "서버가 종료됩니다. 다시 로그인 해주세요.");
//        }
//    }
//    catch (Exception ex)
//    {
//        Console.WriteLine($"[Server] 종료 알림 실패: {ex.Message}");
//    }
//});

app.Run();
