using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CloudApi.Models;
using Microsoft.IdentityModel.Tokens;

namespace CloudApi.Services;

public interface ICustomerAuthService
{
    // 客户 token 和管理员 token 共用同一个 JwtKey（Program 里配的那个），
    // 角色 Claim 不同：管理员是 Admin，客户是 Customer，策略会把它们分开。
    // 生产环境 JwtKey 没配好时，客户登录同样返回 503，绝不签发默认密钥的 token。
    bool IsConfigured { get; }
    string CreateToken(CustomerRecord customer, out DateTimeOffset expiresAt);
}

public sealed class CustomerAuthService : ICustomerAuthService
{
    private readonly string _jwtKey;
    private readonly int _expiresDays;

    public CustomerAuthService(IConfiguration configuration)
    {
        _jwtKey = configuration["Admin:JwtKey"] ?? "";
        _expiresDays = configuration.GetValue<int>("CustomerAuth:TokenExpiresDays", 7);
    }

    public bool IsConfigured => _jwtKey.Length >= 32;

    public string CreateToken(CustomerRecord customer, out DateTimeOffset expiresAt)
    {
        expiresAt = DateTimeOffset.UtcNow.AddDays(Math.Clamp(_expiresDays, 1, 90));
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: new[]
            {
                new Claim(ClaimTypes.Name, customer.Username),
                // Spark 客户端会按 username 这个名字解析 payload，
                // 所以除了标准 Name claim，再显式放一个 username claim。
                new Claim("username", customer.Username),
                new Claim(ClaimTypes.Role, "Customer"),
                new Claim("customer_id", customer.Id.ToString()),
            },
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
