using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace CloudApi.Services;

public interface IAdminAuthService
{
    // 配置不完整时为 false，登录接口直接返回 503，绝不允许用默认密码登录。
    bool IsConfigured { get; }
    bool VerifyCredentials(string username, string password);
    string CreateToken(string username, out DateTimeOffset expiresAt);
}

public sealed class AdminAuthService : IAdminAuthService
{
    private readonly string _username;
    private readonly string _passwordHash;
    private readonly string _jwtKey;
    private readonly int _expiresHours;

    public AdminAuthService(IConfiguration configuration)
    {
        _username = configuration["Admin:Username"] ?? "";
        _passwordHash = configuration["Admin:PasswordHash"] ?? "";
        _jwtKey = configuration["Admin:JwtKey"] ?? "";
        _expiresHours = configuration.GetValue<int>("Admin:JwtExpiresHours", 24);
    }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_username)
        && !string.IsNullOrWhiteSpace(_passwordHash)
        && _jwtKey.Length >= 32;

    public bool VerifyCredentials(string username, string password)
    {
        if (!IsConfigured)
        {
            return false;
        }

        if (!string.Equals(username, _username, StringComparison.Ordinal))
        {
            return false;
        }

        return PasswordHasher.Verify(password, _passwordHash);
    }

    public string CreateToken(string username, out DateTimeOffset expiresAt)
    {
        expiresAt = DateTimeOffset.UtcNow.AddHours(_expiresHours);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: new[]
            {
                new Claim(ClaimTypes.Name, username),
                new Claim(ClaimTypes.Role, "Admin"),
            },
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
