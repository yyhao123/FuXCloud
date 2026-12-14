namespace CloudApi.Endpoints;

/// <summary>根路径与健康检查端点。</summary>
public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/", () => new
        {
            name = "CloudApi",
            version = "1.0.0",
            message = "Hello from AWS Lightsail",
        });

        app.MapGet("/health", () => new
        {
            status = "ok",
            // 动态生成的 UTC 时间，序列化为 ISO 8601 的 Z 结尾形式。
            timestamp = DateTime.UtcNow,
        });
    }
}
