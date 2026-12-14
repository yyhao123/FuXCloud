using CloudApi.Models;

namespace CloudApi.Services;

/// <summary>
/// 第一版实现：返回内存中的固定模拟数据，不访问数据库或外部服务。
/// 注意：这里的 Online 只是演示数据，不代表真实设备连接状态。
/// </summary>
public sealed class DeviceService : IDeviceService
{
    private static readonly DeviceDto[] Devices =
    [
        new DeviceDto(1, "ESP32", "IoT", true),
        new DeviceDto(2, "STM32", "Controller", false),
    ];

    private readonly ILogger<DeviceService> _logger;

    public DeviceService(ILogger<DeviceService> logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<DeviceDto> GetDevices()
    {
        _logger.LogDebug("返回 {Count} 条模拟设备数据", Devices.Length);
        return Devices;
    }
}
