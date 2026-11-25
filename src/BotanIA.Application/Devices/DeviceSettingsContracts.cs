using System.Text.Json.Serialization;

namespace BotanIA.Application.Devices;

public sealed record DeviceSettings(uint Epoch, uint Revision, int LedBrightness, int LogoBrightness,
    int ScreenBrightness, int LogoColor, int LogoEffect, bool Buzzer, int DimSec, string[] Names, bool[]? Enabled = null,
    DeviceWateringSettings? Watering = null);
public sealed record SoilChannel(int Channel, string Name, int Raw, bool Calibrated, bool Valid, decimal? Percent);
public sealed record DeviceState(Guid BootId, DeviceSettings Settings, DateTimeOffset ConfigurationAt,
    DateTimeOffset? TelemetryAt, IReadOnlyList<SoilChannel> Soil, decimal? TankPercent,
    decimal? DistanceCm, bool Service, bool Pump, string? PumpReason, bool PersistenceFault, DeviceWateringRuntime? Watering = null);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceSettingsPatch(int? LedBrightness = null, int? LogoBrightness = null,
    int? ScreenBrightness = null, int? LogoColor = null, int? LogoEffect = null,
    bool? Buzzer = null, int? DimSec = null);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DeviceSettingsRequest(Guid BootId, uint Epoch, uint ExpectedRevision, DeviceSettingsPatch Patch);
public sealed record DeviceSettingsResult(string Id, uint Epoch, uint Revision);
public interface IDeviceSettings
{
    Task<DeviceSettingsResult> SetAsync(string externalId, DeviceState state, DeviceSettingsRequest request, CancellationToken ct);
}

// Internal synchronization, not an editable field in the public settings API.
public interface IDeviceNames
{
    Task<DeviceSettingsResult> SetNamesAsync(string externalId, DeviceState state, string[] names, bool[] enabled, CancellationToken ct);
}
