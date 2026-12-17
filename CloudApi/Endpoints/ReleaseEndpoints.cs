using CloudApi.Services;

namespace CloudApi.Endpoints;

// 公开接口：客户端检查更新和下载安装包用，不需要登录。
// 管理接口在 AdminEndpoints.cs 里，全部要求登录。
public static class ReleaseEndpoints
{
    public static void MapReleaseEndpoints(this WebApplication app)
    {
        // 客户端检查更新：必须带 app 和 platform，channel 默认 stable。
        // app 传产品名（spark / shiguang）时按产品维度查（官网与时光 App 用）；
        // 传具体应用名（EffectConsole 等）时按旧语义查，Spark 现有客户端不受影响。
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

            var channelName = string.IsNullOrWhiteSpace(channel) ? "stable" : channel.Trim().ToLowerInvariant();
            var latest = ReleaseService.IsProduct(app)
                ? await releases.GetLatestByProductAsync(app.Trim(), platform, channelName)
                : await releases.GetLatestAsync(app.Trim(), platform, channelName);
            return latest is null ? Results.NotFound(new { error = "暂无已发布的版本。" }) : Results.Ok(latest);
        });

        // 公开版本列表（已发布）：官网下载页历史版本 + 更新日志页共用。
        // app 传产品名按产品过滤，传应用名按旧语义过滤；platform 可选。
        app.MapGet("/api/releases", async (
            string? app,
            string? platform,
            string? channel,
            IReleaseService releases) =>
        {
            if (string.IsNullOrWhiteSpace(app))
            {
                return Results.BadRequest(new { error = "app 不能为空，例如：?app=shiguang" });
            }

            var channelName = string.IsNullOrWhiteSpace(channel) ? "stable" : channel.Trim().ToLowerInvariant();
            var list = ReleaseService.IsProduct(app)
                ? await releases.ListPublishedAsync(app.Trim(), null, platform, channelName)
                : await releases.ListPublishedAsync(null, app.Trim(), platform, channelName);
            return Results.Ok(list);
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
