using System.Text;
using CloudApi.Endpoints;
using CloudApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Tokens;

// 生成管理员密码哈希的小工具，不启动服务：
//   dotnet run -- admin-hash <新密码>
// 把输出的哈希填进 appsettings.json 的 Admin:PasswordHash。
// 这个命令要在 CloudApi 目录里跑，且密码不要写进任何提交记录里。
if (args.Length >= 2 && args[0] == "admin-hash")
{
    Console.WriteLine(PasswordHasher.Generate(args[1]));
    return;
}

var builder = WebApplication.CreateBuilder(args);

// 内置 ProblemDetails：生产环境下异常统一返回 ProblemDetails，
// 且不向客户端暴露详细异常堆栈。
builder.Services.AddProblemDetails();

// 内置依赖注入：后续替换为 SQLite 等实现时，只改这一行注册。
builder.Services.AddSingleton<IDeviceService, DeviceService>();
builder.Services.AddSingleton<IReleaseService, ReleaseService>();
builder.Services.AddSingleton<IAdminAuthService, AdminAuthService>();
builder.Services.AddSingleton<ICustomerService, CustomerService>();
builder.Services.AddSingleton<ICustomerAuthService, CustomerAuthService>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<IVerificationCodeService, VerificationCodeService>();
builder.Services.AddSingleton<ISparkTokenService, SparkTokenService>();
builder.Services.AddSingleton<IBackupService, BackupService>();
builder.Services.AddSingleton<IFixtureLibraryService, FixtureLibraryService>();
builder.Services.AddSingleton<ISupportLinkService, SupportLinkService>();

// CORS：只允许配置里的前端来源，不用 * 通配。
// 本地开发默认是 http://localhost:5173（Vite 开发服务器）。
// 前端上线域名确定后，把它加进 appsettings.json 的 Cors.AllowedOrigins，
// 再重启后端即可；写接口公开之前，一定要先加认证，不要只靠 CORS 保护。
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        policy.WithOrigins(corsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// 管理员登录用的 JWT。生产环境如果 JwtKey 没配好，登录接口会直接返回 503，
// 绝不允许用默认密钥签发 token；这里没配时用随机密钥，只是让认证中间件
// 能正常启动，不代表可以登录。
var jwtKey = builder.Configuration["Admin:JwtKey"] ?? "";
if (jwtKey.Length < 32)
{
    jwtKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ClockSkew = TimeSpan.FromMinutes(1),
        };
    });
builder.Services.AddAuthorization(options =>
{
    // 管理接口只能管理员调，客户 token 调管理接口会返回 403。
    // 客户接口只能客户调，管理员 token 调客户接口同样会返回 403。
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("Admin"));
    options.AddPolicy("CustomerOnly", policy => policy.RequireRole("Customer"));
});

// 安装包上传上限 500 MB：表单和 Kestrel 两处都要放开，否则大文件会被拦。
const long maxUploadBytes = 500L * 1024 * 1024;
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = maxUploadBytes;
});
builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = maxUploadBytes;
});

var app = builder.Build();

// 开发环境显示详细错误页（仅本地调试用）；生产环境走异常处理中间件。
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler();
}

// CORS 中间件要在端点映射之前启用。
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.Logger.LogInformation(
    "CloudApi 已启动，环境：{Environment}，监听地址由 appsettings 或 ASPNETCORE_URLS 决定",
    app.Environment.EnvironmentName);

// 版本库初始化：建 data 目录、releases 目录和 SQLite 表。
// 放在启动时做一次，后面接口直接用，不用每次请求都建表。
var releaseService = app.Services.GetRequiredService<IReleaseService>();
await releaseService.InitializeAsync();
var customerService = app.Services.GetRequiredService<ICustomerService>();
await customerService.InitializeAsync();
var verificationService = app.Services.GetRequiredService<IVerificationCodeService>();
await verificationService.InitializeAsync();
var backupService = app.Services.GetRequiredService<IBackupService>();
await backupService.InitializeAsync();
var fixtureService = app.Services.GetRequiredService<IFixtureLibraryService>();
await fixtureService.InitializeAsync();
var supportService = app.Services.GetRequiredService<ISupportLinkService>();
await supportService.InitializeAsync();

app.MapHealthEndpoints();
app.MapSystemEndpoints();
app.MapDeviceEndpoints();
app.MapReleaseEndpoints();
app.MapAdminEndpoints();
app.MapAdminCustomerEndpoints();
app.MapCustomerAuthEndpoints();
app.MapSparkEndpoints();
app.MapAdminSparkEndpoints();

app.Run();
