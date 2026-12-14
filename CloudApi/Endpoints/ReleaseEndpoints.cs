using CloudApi.Services;

namespace CloudApi.Endpoints;

// 公开接口：客户端检查更新和下载安装包用，不需要登录。
// 管理接口在 AdminEndpoints.cs 里，全部要求登录。
public static class ReleaseEndpoints
{
    public static void MapReleaseEndpoints(this WebApplication app)
    {
        // 客户端检查更新：必须带 app 和 platform，channel 默认 stable。
        // 只返回已发布的版本里 SemVer 最大的那一个。
        app.MapGet("/api/releases/latest", async (
            string? app,
            string? platform,
            string? channel,
            IReleaseService releases) =>
        {
            if (string.IsNullOrWhiteSpace(app) || string.IsNullOrWhiteSpace(platform))
            {
                return Results.BadRequest(new { error = "app 和 platform 不能为空，例如：?app=AvaloniaApp&platform=windows-x64" });
            }

            platform = platform.Trim().ToLowerInvariant();
            if (!ReleaseService.AllowedPlatforms.Contains(platform))
            {
                return Results.BadRequest(new { error = $"不支持的平台：{platform}。第一阶段只支持 {string.Join("、", ReleaseService.AllowedPlatforms)}。" });
            }

            var latest = await releases.GetLatestAsync(
                app.Trim(),
                platform,
                string.IsNullOrWhiteSpace(channel) ? "stable" : channel.Trim().ToLowerInvariant());
            return latest is null ? Results.NotFound(new { error = "暂无已发布的版本。" }) : Results.Ok(latest);
        });

        // 下载安装包：只允许已发布的版本，未发布、不存在都返回 404，
        // 不区分原因，避免探测未发布版本。
        app.MapGet("/api/releases/{id:long}/download", async (long id, IReleaseService releases) =>
        {
            var record = await releases.GetByIdAsync(id);
            if (record is null || !record.IsPublished)
            {
                return Results.NotFound(new { error = "版本不存在或未发布。" });
            }

            var path = releases.GetFilePath(record);
            if (!File.Exists(path))
            {
                return Results.Problem("安装包文件不存在，请联系管理员重新上传。", statusCode: 500);
            }

            var stream = File.OpenRead(path);
            return Results.File(stream, "application/octet-stream", record.OriginalFileName, enableRangeProcessing: true);
        });
    }
}
