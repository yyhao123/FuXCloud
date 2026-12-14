using CloudApi.Models;

namespace CloudApi.Services;

/// <summary>
/// 设备查询服务抽象。后续替换为 SQLite 或其他持久化实现时，
/// 只需提供新的实现并在 Program.cs 中替换注册即可，调用方不用改。
/// </summary>
public interface IDeviceService
{
    IReadOnlyList<DeviceDto> GetDevices();
}
