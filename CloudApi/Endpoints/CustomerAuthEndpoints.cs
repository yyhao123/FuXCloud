using System.Security.Claims;
using CloudApi.Models;
using CloudApi.Services;

namespace CloudApi.Endpoints;

// 客户端认证接口：Avalonia 客户端用，不是网站登录。
// 注册和登录是公开的（客户端要先拿到 token 才能调云端接口），
// 自己资料要求客户角色。版本和下载保持公开不变，注册不是为了查版本，
// 是为了以后其他的云端数据。
public static class CustomerAuthEndpoints
{
    public static void MapCustomerAuthEndpoints(this WebApplication app)
    {
        var auth = app.MapGroup("/api/auth");

        // 客户端注册：默认直接可用（Status = Normal），不需要管理员审核。
        // 成功后直接返回 token，客户端不用再调一次登录。
        auth.MapPost("/register", async (CreateCustomerRequest request, ICustomerService customers, ICustomerAuthService authService) =>
        {
            if (!authService.IsConfigured)
            {
                return Results.Problem("客户认证未配置：请在服务器上配好 JwtKey，再重启服务。", statusCode: 503);
            }

            try
            {
                var record = await customers.CreateAsync(request, source: "Client");
                var token = authService.CreateToken(record, out var expiresAt);
                return Results.Created($"/api/auth/me", new CustomerAuthResponse
                {
                    Token = token,
                    ExpiresAt = expiresAt,
                    Customer = customers.ToDto(record),
                });
            }
            catch (InvalidCustomerException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (DuplicateCustomerException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        });

        auth.MapPost("/login", async (LoginRequest request, ICustomerService customers, ICustomerAuthService authService) =>
        {
            if (!authService.IsConfigured)
            {
                return Results.Problem("客户认证未配置：请在服务器上配好 JwtKey，再重启服务。", statusCode: 503);
            }

            try
            {
                var record = await customers.ValidateLoginAsync(request.Username, request.Password);
                await customers.UpdateLastLoginAsync(record.Id);
                var token = authService.CreateToken(record, out var expiresAt);
                return Results.Ok(new CustomerAuthResponse
                {
                    Token = token,
                    ExpiresAt = expiresAt,
                    Customer = customers.ToDto(record),
                });
            }
            catch (CustomerLoginFailedException ex)
            {
                // 禁用和过期也走 403 吗？这里统一用 403 + 具体原因，
                // 客户端要把原因原样显示给用户，不要只显示“登录失败”。
                // 密码错误用 401，避免和禁用、过期混在一起。
                var statusCode = ex.Message.Contains("禁用") || ex.Message.Contains("过期") || ex.Message.Contains("尚未开始")
                    ? 403
                    : 401;
                return Results.Json(new { error = ex.Message }, statusCode: statusCode);
            }
        });

        auth.MapGet("/me", async (ClaimsPrincipal user, ICustomerService customers) =>
        {
            var customerId = user.FindFirstValue("customer_id");
            if (customerId is null || !long.TryParse(customerId, out var id))
            {
                return Results.Forbid();
            }

            var record = await customers.GetByIdAsync(id);
            if (record is null)
            {
                return Results.NotFound(new { error = "客户不存在。" });
            }

            return Results.Ok(customers.ToDto(record));
        }).RequireAuthorization("CustomerOnly");
    }
}
