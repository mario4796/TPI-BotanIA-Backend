using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Devices;

public sealed record RegisterDeviceRequest(
    [Required, StringLength(64)] string ExternalId,
    [Required, StringLength(100)] string Name,
    Guid LocationId, Guid? LocationAreaId, Guid? PlantId = null);
public sealed record UpdateDeviceRequest(
    [Required, StringLength(100)] string Name, Guid LocationId, Guid? LocationAreaId);
public sealed record AssignDeviceRequest(Guid? PlantId);
public sealed record SensorValueDto(Guid Id, string SensorKey, string MeasurementType, string Unit,
    bool Enabled, decimal? Value, DateTimeOffset? ObservedAt, string? Quality, bool Available);
public sealed record DeviceDto(Guid Id, string ExternalId, string Name, string? Model,
    string? FirmwareVersion, Guid LocationId, Guid? LocationAreaId, Guid? PlantId,
    string Status, DateTimeOffset? LastSeenAt, int? Rssi, IReadOnlyList<SensorValueDto> Sensors, int? LedBrightness = null);
public sealed record ReadingDto(long Id, Guid SensorId, string SensorKey, string Unit,
    DateTimeOffset ObservedAt, DateTimeOffset ReceivedAt, decimal Value, string Quality);
public sealed record ReadingPage(IReadOnlyList<ReadingDto> Items, long? NextBeforeId);
public sealed record DeviceEvent(Guid OwnerUserId, Guid DeviceId, string Kind, DateTimeOffset At);
public sealed record TelemetryEnvelope(int Version, Guid BootId, long Sequence,
    DateTimeOffset ObservedAt, string? FirmwareVersion, int? Rssi, TelemetryValues? Readings, int? LedBrightness = null);
public sealed record TelemetryValues(decimal? Temperature, decimal? AirHumidity,
    decimal? SoilMoisture, decimal? Light, int? SoilAdc, int? LightAdc);
// LWT: generar el JSON con el bootId actual antes de conectar al broker.
public sealed record DeviceStatusEnvelope(int Version, Guid BootId, string Status);
public sealed record TelemetrySample(string Key, decimal Value, string Quality);
public sealed record ValidatedTelemetry(TelemetryEnvelope Envelope,
    IReadOnlyList<TelemetrySample> Samples, JsonDocument RawPayload);

public enum DeviceError { Invalid, NotFound, Unauthorized, Forbidden, Conflict }
public sealed class DeviceException(DeviceError error, string message) : Exception(message)
{
    public DeviceError Error { get; } = error;
}

public interface IDeviceEventPublisher
{
    Task PublishAsync(DeviceEvent change, CancellationToken cancellationToken);
}

// Puerto de persistencia: todas las mutaciones se realizan atomicamente.
public interface IDeviceStore
{
    Task<DeviceLookupDto> LookupAsync(Guid owner, string externalId, CancellationToken ct);
    Task<IReadOnlyList<DeviceDto>> ListAsync(Guid owner, int offset, int limit, CancellationToken ct);
    Task<DeviceDto?> GetAsync(Guid owner, Guid id, CancellationToken ct);
    Task<DeviceDto> RegisterAsync(Guid owner, RegisterDeviceRequest request, DateTimeOffset now, CancellationToken ct);
    Task UpdateAsync(Guid owner, Guid id, UpdateDeviceRequest request, DateTimeOffset now, CancellationToken ct);
    Task AssignAsync(Guid owner, Guid id, Guid? plantId, DateTimeOffset now, CancellationToken ct);
    Task RetireAsync(Guid owner, Guid id, DateTimeOffset now, CancellationToken ct);
    Task<ReadingPage> HistoryAsync(Guid owner, Guid? deviceId, Guid? plantId, Guid? sensorId,
        DateTimeOffset from, DateTimeOffset to, long? beforeId, int limit, CancellationToken ct);
    Task<DeviceEvent?> IngestAsync(string externalId, ValidatedTelemetry telemetry, DateTimeOffset now, CancellationToken ct);
    Task<DeviceEvent?> StatusAsync(string externalId, DeviceStatusEnvelope status, DateTimeOffset now, CancellationToken ct);
    Task<IReadOnlyList<DeviceEvent>> MarkOfflineAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken ct);
}

public sealed record LedBrightnessRequest([Range(15, 50)] int Brightness);
public sealed record LedBrightnessResult(int Brightness);
public interface IDeviceLighting
{
    Task<LedBrightnessResult> SetAsync(string externalId, int brightness, CancellationToken ct);
}
