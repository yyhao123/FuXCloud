namespace CloudApi.Models;

/// <summary>
/// 设备信息的传输对象（第一版为内存模拟数据）。
/// </summary>
/// <param name="Id">设备编号。</param>
/// <param name="Name">设备名称，如 ESP32、STM32。</param>
/// <param name="Type">设备类型，如 IoT、Controller。</param>
/// <param name="Online">演示用的在线状态，不代表真实设备连接状态。</param>
public sealed record DeviceDto(int Id, string Name, string Type, bool Online);
