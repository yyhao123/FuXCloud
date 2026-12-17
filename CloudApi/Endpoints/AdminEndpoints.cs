using CloudApi.Models;
using CloudApi.Services;

namespace CloudApi.Endpoints;

// 管理接口：除了登录，全部要求 JWT 登录。
// 上传接口是整个系统最危险的接口，绝不能公开。
public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin");

        admin.MapPost("/login", (LoginRequest request, IAdminAuthService auth) =>
        {
            if (!auth.IsConfigured)
            {
                return Results.Problem(
                    "管理员账号未配置：请在服务器的 appsettings.json 里填好 Admin:Username、Admin:PasswordHash 和 Admin:JwtKey，再重启服务。",
                    statusCode: 503);
            }

            if (!auth.VerifyCredentials(request.Username, request.Password))
            {
                // 故意不区分是用户名错还是密码错，避免被枚举。
                return Results.Unauthorized();
            }

            var token = auth.CreateToken(request.Username, out var expiresAt);
            return Results.Ok(new LoginResponse
            {
                Token = token,
                ExpiresAt = expiresAt,
                Username = request.Username,
            });
        });

        admin.MapGet("/releases", async (string? app, string? platform, string? product, IReleaseService releases) =>
        {
            var list = await releases.ListAsync(app, platform, product);
            return Results.Ok(list);
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/releases", async (HttpRequest request, IReleaseService releases) =>
        {
            IFormCollection form;
            try
            {
                form = await request.ReadFormAsync();
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                return Results.BadRequest(new { error = "表单读取失败，文件可能超过大小上限或上传中断。" });
            }

            var file = form.Files.Count > 0 ? form.Files[0] : null;
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { error = "请先选择安装包文件。" });
            }

            var appName = form["app"].ToString();
            var version = form["version"].ToString();
            var platform = form["platform"].ToString();
            var channel = form["channel"].ToString();
            var notes = form["releaseNotes"].ToString();
            var product = form["product"].ToString();
            var changelog = form["changelog"].ToString();
            var isMandatory = bool.TryParse(form["isMandatory"].ToString(), out var mandatory) && mandatory;
            var isPublished = !bool.TryParse(form["isPublished"].ToString(), out var published) || published;

            try
            {
                await using var stream = file.OpenReadStream();
                var record = await releases.CreateAsync(
                    product, appName, version, platform, channel, notes, changelog,
                    isMandatory, isPublished, file.FileName, stream);
                return Results.Created($"/api/releases/{record.Id}/download", releases.ToDto(record));
            }
            catch (InvalidReleaseException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (DuplicateReleaseException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/releases/{id:long}/publish", async (long id, PublishRequest request, IReleaseService releases) =>
        {
            var updated = await releases.SetPublishedAsync(id, request.IsPublished);
            return updated is null ? Results.NotFound(new { error = "版本不存在。" }) : Results.Ok(updated);
        }).RequireAuthorization("AdminOnly");

        // 编辑已上传版本的文案（官网更新日志 / 客户端弹窗文案 / 产品归属），不重新上传文件。
        admin.MapPatch("/releases/{id:long}", async (long id, UpdateReleaseRequest request, IReleaseService releases) =>
        {
            try
            {
                var updated = await releases.UpdateAsync(id, request.Product, request.ReleaseNotes, request.Changelog);
                return updated is null ? Results.NotFound(new { error = "版本不存在。" }) : Results.Ok(updated);
            }
            catch (InvalidReleaseException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapDelete("/releases/{id:long}", async (long id, IReleaseService releases) =>
        {
            var deleted = await releases.DeleteAsync(id);
            return deleted ? Results.NoContent() : Results.NotFound(new { error = "版本不存在。" });
        }).RequireAuthorization("AdminOnly");
    }
}
