using CloudApi.Services;

namespace CloudApi.Endpoints;

/// <summary>设备端点。只依赖 IDeviceService，不直接依赖具体实现。</summary>
public static class DeviceEndpoints
{
    public static void MapDeviceEndpoints(this WebApplication app)
    {
        app.MapGet("/api/devices", (IDeviceService deviceService) => deviceService.GetDevices());
    }
}
