using System.Text;
using CloudApi.Models;
using CloudApi.Services;

namespace CloudApi.Endpoints;

// 客户管理接口：全部要求管理员角色，客户 token 调这些接口会返回 403。
// 这里管的是 Avalonia 客户端的注册账号，不是网站登录账号，
// 网站上没有客户登录页。
public static class AdminCustomerEndpoints
{
    public static void MapAdminCustomerEndpoints(this WebApplication app)
    {
        var customers = app.MapGroup("/api/admin/customers").RequireAuthorization("AdminOnly");

        customers.MapGet("/", async (
            ICustomerService service,
            string? username = null,
            string? company = null,
            string? country = null,
            string? status = null,
            int page = 1,
            int pageSize = 10) =>
        {
            // page / pageSize 带默认值才是可选参数，不带默认值时没传会直接 400。
            var result = await service.ListAsync(username, company, country, status, page, pageSize);
            return Results.Ok(result);
        });

        customers.MapPost("/", async (CreateCustomerRequest request, ICustomerService service) =>
        {
            try
            {
                var record = await service.CreateAsync(request, source: "Admin");
                return Results.Created($"/api/admin/customers/{record.Id}", service.ToDto(record));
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

        customers.MapPut("/{id:long}", async (long id, UpdateCustomerRequest request, ICustomerService service) =>
        {
            try
            {
                var updated = await service.UpdateAsync(id, request);
                return updated is null ? Results.NotFound(new { error = "客户不存在。" }) : Results.Ok(updated);
            }
            catch (InvalidCustomerException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        customers.MapPost("/{id:long}/reset-password", async (long id, ResetCustomerPasswordRequest request, ICustomerService service) =>
        {
            try
            {
                var ok = await service.ResetPasswordAsync(id, request.NewPassword);
                return ok ? Results.NoContent() : Results.NotFound(new { error = "客户不存在。" });
            }
            catch (InvalidCustomerException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        customers.MapPost("/{id:long}/status", async (long id, SetCustomerStatusRequest request, ICustomerService service) =>
        {
            try
            {
                var updated = await service.SetStatusAsync(id, request.Status);
                return updated is null ? Results.NotFound(new { error = "客户不存在。" }) : Results.Ok(updated);
            }
            catch (InvalidCustomerException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        // 导出：按当前查询条件导出 CSV，Excel 能打开，带 UTF-8 BOM，
        // 不含密码哈希。注意这条路由要在 /{id} 之前吗？
        // 不用：/{id:long} 只匹配数字，export 不是数字，不会冲突。
        customers.MapGet("/export", async (
            string? username,
            string? company,
            string? country,
            string? status,
            ICustomerService service) =>
        {
            var result = await service.ListAsync(username, company, country, status, page: 1, pageSize: 100);
            // 导出要拿全部符合条件的数据，不是只拿第一页 100 条：
            // 如果总数超过 100，分页拿完再拼。
            var all = new List<CustomerDto>(result.Items);
            var page = 2;
            while (all.Count < result.Total)
            {
                var next = await service.ListAsync(username, company, country, status, page, 100);
                if (next.Items.Count == 0)
                {
                    break;
                }

                all.AddRange(next.Items);
                page++;
            }

            var builder = new StringBuilder();
            builder.Append("用户名,国家,公司名称,职务,电话,授权开始日期,授权结束日期,状态,注册来源,最后登录时间,创建时间\n");
            foreach (var item in all)
            {
                builder.Append(string.Join(",", new[]
                {
                    Csv(item.Username),
                    Csv(item.Country),
                    Csv(item.CompanyName),
                    Csv(item.JobTitle),
                    Csv(item.Phone),
                    Csv(item.AuthStartDate ?? ""),
                    Csv(item.AuthEndDate ?? ""),
                    Csv(item.Status == "Normal" ? "正常" : "禁用"),
                    Csv(item.Source == "Client" ? "客户端注册" : "后台添加"),
                    Csv(item.LastLoginAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? ""),
                    Csv(item.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss")),
                }));
                builder.Append('\n');
            }

            var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(builder.ToString());
            var fileName = $"customers-{DateTime.UtcNow:yyyyMMdd}.csv";
            return Results.File(bytes, "text/csv", fileName);
        });
    }

    private static string Csv(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        return value;
    }
}
