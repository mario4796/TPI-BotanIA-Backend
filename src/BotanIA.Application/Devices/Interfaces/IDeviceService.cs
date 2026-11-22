namespace BotanIA.Application.Devices.Interfaces;

public interface IDeviceService
{
    Task EnsureAccessAsync(Guid user, CancellationToken ct);
    Task<BotanIA.Application.Devices.DeviceLookupDto> LookupAsync(Guid user, BotanIA.Application.Devices.DeviceLookupRequest request, CancellationToken ct);
    Task<IReadOnlyList<BotanIA.Application.Devices.DeviceDto>> ListAsync(Guid user, int offset, int limit, CancellationToken ct);
    Task<BotanIA.Application.Devices.DeviceDto> GetAsync(Guid user, Guid id, CancellationToken ct);
    Task<BotanIA.Application.Devices.DeviceDto> RegisterAsync(Guid user, BotanIA.Application.Devices.RegisterDeviceRequest request, CancellationToken ct);
    Task UpdateAsync(Guid user, Guid id, BotanIA.Application.Devices.UpdateDeviceRequest request, CancellationToken ct);
    Task AssignAsync(Guid user, Guid id, Guid? plantId, int channel, CancellationToken ct);
    Task RetireAsync(Guid user, Guid id, CancellationToken ct);
    Task<BotanIA.Application.Devices.ReadingPage> HistoryAsync(Guid user, Guid? deviceId, Guid? plantId, Guid? sensorId,
        DateTimeOffset from, DateTimeOffset to, long? beforeId, int limit, CancellationToken ct);
}

