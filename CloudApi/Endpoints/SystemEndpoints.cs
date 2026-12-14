using System.Diagnostics;
using System.Runtime.InteropServices;

namespace CloudApi.Endpoints;

/// <summary>系统信息端点。只返回非敏感的运行时信息。</summary>
public static class SystemEndpoints
{
    public static void MapSystemEndpoints(this WebApplication app)
    {
        app.MapGet("/api/system/info", () =>
        {
            // 用进程启动时间计算运行时长，比在启动时记录时间点更可靠，
            // 且不依赖任何外部服务。
            using var process = Process.GetCurrentProcess();
            var uptime = DateTimeOffset.UtcNow - process.StartTime.ToUniversalTime();

            return new
            {
                application = "CloudApi",
                // 只取主版本号，与需求示例的 ".NET 10" 一致。
                framework = $".NET {Environment.Version.Major}",
                os = GetOperatingSystemName(),
                architecture = RuntimeInformation.OSArchitecture.ToString(),
                uptimeSeconds = (long)uptime.TotalSeconds,
            };
        });
    }

    private static string GetOperatingSystemName()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            return "Linux";
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return "Windows";
        }

        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            return "macOS";
        }

        // 兜底：返回 RuntimeInformation 的原始描述，不返回敏感信息。
        return RuntimeInformation.OSDescription;
    }
}
