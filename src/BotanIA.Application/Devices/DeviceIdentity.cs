using System.ComponentModel.DataAnnotations;

namespace BotanIA.Application.Devices;

public sealed record DeviceLookupRequest([Required, StringLength(64)] string ExternalId);
public sealed record DeviceLookupDto(string ExternalId, string Model);

public static class DeviceIdentity
{
    public const string PrototypeId = "esp32-botania-01";
    public const string Model = "YD-ESP32-S3 N16R8";

    // El QR contiene exactamente este texto, igual que la entrada manual.
    public static string Normalize(string? value)
    {
        if (!string.Equals(value?.Trim(), PrototypeId, StringComparison.OrdinalIgnoreCase))
            throw new DeviceException(DeviceError.Invalid, "ID no reconocido. Para este prototipo usa esp32-botania-01.");
        return PrototypeId;
    }
}
