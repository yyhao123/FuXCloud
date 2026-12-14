using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CloudApi.Models;
using Microsoft.IdentityModel.Tokens;

namespace CloudApi.Services;

// Spark 手动验 token：不能用 RequireAuthorization，因为认证中间件失败时
// 会直接返回 HTTP 401/403，破坏“所有 Spark 接口一律 HTTP 200 + 外壳失败”的约定。
// 兼容三种取 token 的方式，优先级按规范：query token -> Customer-Token 头 ->
// Authorization: Bearer，验的都是同一张 7 天客户 JWT。
public sealed class SparkTokenResult
{
    public CustomerRecord? Customer { get; set; }
    public int ErrorCode { get; set; }
    public string ErrorMessage { get; set; } = "";
    public string Token { get; set; } = "";
    public bool IsValid => Customer is not null;
}

public interface ISparkTokenService
{
    Task<SparkTokenResult> ValidateAsync(HttpRequest request);
    string? ExtractToken(HttpRequest request);
}

public sealed class SparkTokenService : ISparkTokenService
{
    private readonly string _jwtKey;
    private readonly ICustomerService _customers;

    public SparkTokenService(IConfiguration configuration, ICustomerService customers)
    {
        _jwtKey = configuration["Admin:JwtKey"] ?? "";
        _customers = customers;
    }

    public string? ExtractToken(HttpRequest request)
    {
        // 1. Query：agentFileUpload / agentFileDownload 用 ?token=
        if (request.Query.TryGetValue("token", out var queryToken)
            && !string.IsNullOrWhiteSpace(queryToken))
        {
            return queryToken.ToString();
        }

        // 2. 自定义头：灯库查询用 Customer-Token
        if (request.Headers.TryGetValue("Customer-Token", out var headerToken)
            && !string.IsNullOrWhiteSpace(headerToken))
        {
            return headerToken.ToString();
        }

        // 3. 标准头：未来演进用 Authorization: Bearer
        var auth = request.Headers.Authorization.ToString();
        if (auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var bearer = auth["Bearer ".Length..].Trim();
            if (bearer.Length > 0)
            {
                return bearer;
            }
        }

        return null;
    }

    public async Task<SparkTokenResult> ValidateAsync(HttpRequest request)
    {
        var token = ExtractToken(request);
        if (string.IsNullOrWhiteSpace(token))
        {
            return new SparkTokenResult { ErrorCode = 401, ErrorMessage = "未登录，请先登录。" };
        }

        if (_jwtKey.Length < 32)
        {
            return new SparkTokenResult { ErrorCode = 500, ErrorMessage = "客户认证未配置，请联系管理员。" };
        }

        ClaimsPrincipal principal;
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtKey)),
                ClockSkew = TimeSpan.FromMinutes(1),
            };
            principal = handler.ValidateToken(token, parameters, out _);
        }
        catch
        {
            // 签名不对、过期、格式不对，统一当成未登录，不区分原因。
            return new SparkTokenResult { ErrorCode = 401, ErrorMessage = "登录已过期或无效，请重新登录。" };
        }

        // 必须是客户角色：管理员 token 不能用来调备份、灯库这些客户接口。
        var role = principal.FindFirstValue(ClaimTypes.Role)
            ?? principal.FindFirstValue("role");
        if (role != "Customer")
        {
            return new SparkTokenResult { ErrorCode = 403, ErrorMessage = "没有操作权限。" };
        }

        var customerIdText = principal.FindFirstValue("customer_id");
        if (customerIdText is null || !long.TryParse(customerIdText, out var customerId))
        {
            return new SparkTokenResult { ErrorCode = 401, ErrorMessage = "登录已过期或无效，请重新登录。" };
        }

        var record = await _customers.GetByIdAsync(customerId);
        if (record is null)
        {
            return new SparkTokenResult { ErrorCode = 401, ErrorMessage = "账号不存在，请重新登录。" };
        }

        if (record.Status != "Normal")
        {
            return new SparkTokenResult { ErrorCode = 403, ErrorMessage = "账号已禁用，请联系管理员。" };
        }

        if (record.AuthEndDate is not null
            && DateOnly.TryParse(record.AuthEndDate, out var end)
            && DateOnly.FromDateTime(DateTime.UtcNow) > end)
        {
            return new SparkTokenResult { ErrorCode = 403, ErrorMessage = "授权已过期，请联系管理员。" };
        }

        if (record.AuthStartDate is not null
            && DateOnly.TryParse(record.AuthStartDate, out var start)
            && DateOnly.FromDateTime(DateTime.UtcNow) < start)
        {
            return new SparkTokenResult { ErrorCode = 403, ErrorMessage = "授权尚未开始，请联系管理员。" };
        }

        return new SparkTokenResult { Customer = record, Token = token };
    }
}

// Spark 公共小工具：公开地址生成、北京时间显示、哈希计算。
public static class SparkHelpers
{
    // 公开地址必须来自配置，不能用请求的 scheme/host 拼，
    // 因为反向代理后面 API 自己看到的是 http://127.0.0.1:8080，
    // 拼出来客户端拿去下载会失败或被当成非 HTTPS 拦掉。
    public static string PublicBaseUrl(IConfiguration configuration)
    {
        var configured = (configuration["Spark:PublicBaseUrl"] ?? "").Trim().TrimEnd('/');
        return configured.Length > 0 ? configured : "https://20250128.top";
    }

    // 服务器存的是 UTC，规范示例里是北京时间字符串，这里统一转 +8 再格式化。
    public static string ToBeijingString(DateTimeOffset value) =>
        value.UtcDateTime.AddHours(8).ToString("yyyy-MM-dd HH:mm:ss");

    // 一次读文件同时算 SHA256 和 MD5，避免 500MB 大包读两遍。
    public static async Task<(string Sha256, string Md5)> ComputeHashesAsync(string path)
    {
        using var sha = System.Security.Cryptography.IncrementalHash.CreateHash(
            System.Security.Cryptography.HashAlgorithmName.SHA256);
        using var md5 = System.Security.Cryptography.IncrementalHash.CreateHash(
            System.Security.Cryptography.HashAlgorithmName.MD5);
        await using var input = File.OpenRead(path);
        var buffer = new byte[81920];
        int read;
        while ((read = await input.ReadAsync(buffer)) > 0)
        {
            sha.AppendData(buffer, 0, read);
            md5.AppendData(buffer, 0, read);
        }

        return (
            Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant(),
            Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant());
    }
}
