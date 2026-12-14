using CloudApi.Models;
using CloudApi.Services;

namespace CloudApi.Endpoints;

// Spark 后台管理接口：技术支持链接和灯库的管理，全部要求管理员角色。
// 灯库第一版只预留查询接口，这里先把管理上传接口也做出来，
// 等第一批灯库 zip 到手，管理员直接用这个接口上传，不用再改后端。
public static class AdminSparkEndpoints
{
    public static void MapAdminSparkEndpoints(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin");

        admin.MapGet("/support-links", async (ISupportLinkService supports) =>
        {
            var list = await supports.ListAllAsync();
            return Results.Ok(list.Select(supports.ToDto).ToList());
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/support-links", async (CreateSupportLinkRequest request, ISupportLinkService supports) =>
        {
            try
            {
                var record = await supports.CreateAsync(request);
                return Results.Created($"/api/admin/support-links/{record.Id}", supports.ToDto(record));
            }
            catch (SparkFileException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapPut("/support-links/{id:long}", async (long id, UpdateSupportLinkRequest request, ISupportLinkService supports) =>
        {
            try
            {
                var updated = await supports.UpdateAsync(id, request);
                return updated is null
                    ? Results.NotFound(new { error = "技术支持链接不存在。" })
                    : Results.Ok(supports.ToDto(updated));
            }
            catch (SparkFileException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapDelete("/support-links/{id:long}", async (long id, ISupportLinkService supports) =>
        {
            var deleted = await supports.DeleteAsync(id);
            return deleted ? Results.NoContent() : Results.NotFound(new { error = "技术支持链接不存在。" });
        }).RequireAuthorization("AdminOnly");

        admin.MapGet("/fixture-libraries", async (IFixtureLibraryService fixtures) =>
        {
            var list = await fixtures.ListAsync();
            return Results.Ok(list.Select(ToAdminDto).ToList());
        }).RequireAuthorization("AdminOnly");

        admin.MapPost("/fixture-libraries", async (HttpRequest request, IFixtureLibraryService fixtures) =>
        {
            IFormCollection form;
            try
            {
                form = await request.ReadFormAsync();
            }
            catch
            {
                return Results.BadRequest(new { error = "表单读取失败，文件可能超过大小上限或上传中断。" });
            }

            var file = form.Files["file"] ?? (form.Files.Count > 0 ? form.Files[0] : null);
            if (file is null || file.Length == 0)
            {
                return Results.BadRequest(new { error = "请先选择灯库文件。" });
            }

            var createRequest = new CreateFixtureLibraryRequest
            {
                LibraryCode = form["libraryCode"].ToString(),
                VersionNo = int.TryParse(form["versionNo"].ToString(), out var versionNo) ? versionNo : 0,
                ProductCount = int.TryParse(form["productCount"].ToString(), out var products) ? products : 0,
                ImageCount = int.TryParse(form["imageCount"].ToString(), out var images) ? images : 0,
                WarningCount = int.TryParse(form["warningCount"].ToString(), out var warnings) ? warnings : 0,
                Remark = form["remark"].ToString(),
                FinishTime = form["finishTime"].ToString(),
                IsPublished = !bool.TryParse(form["isPublished"].ToString(), out var published) || published,
            };

            try
            {
                await using var stream = file.OpenReadStream();
                var record = await fixtures.CreateAsync(createRequest, file.FileName, stream);
                return Results.Created($"/api/admin/fixture-libraries/{record.Id}", ToAdminDto(record));
            }
            catch (SparkFileException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        }).RequireAuthorization("AdminOnly");

        admin.MapDelete("/fixture-libraries/{id:long}", async (long id, IFixtureLibraryService fixtures) =>
        {
            var deleted = await fixtures.DeleteAsync(id);
            return deleted ? Results.NoContent() : Results.NotFound(new { error = "灯库不存在。" });
        }).RequireAuthorization("AdminOnly");
    }

    // 管理列表里不给 StoredFileName，那是服务器内部文件名，绝不能外泄。
    private static object ToAdminDto(FixtureLibraryRecord record) => new
    {
        id = record.Id,
        libraryCode = record.LibraryCode,
        versionNo = record.VersionNo,
        status = record.Status,
        originalFileName = record.OriginalFileName,
        zipSize = record.ZipSize,
        sha256 = record.Sha256,
        productCount = record.ProductCount,
        imageCount = record.ImageCount,
        warningCount = record.WarningCount,
        remark = record.Remark,
        finishTime = record.FinishTime,
        isPublished = record.IsPublished,
        createdAt = record.CreatedAt,
    };
}
