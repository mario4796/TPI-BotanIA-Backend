using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace BotanIA.Application.Devices;

public sealed record DeviceLookupRequest([Required, StringLength(64)] string ExternalId);
public sealed record DeviceLookupDto(string ExternalId, string Model, bool AlreadyRegistered = false);

public static class DeviceIdentity
{
    public const string PrototypeId = "esp32-botania-01";
    public const string Model = "YD-ESP32-S3 N16R8";

    // El QR contiene exactamente este texto, igual que la entrada manual.
    public static string Normalize(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant();
        if (normalized is null || !Regex.IsMatch(normalized, @"\Aesp32-botania-(?!00)[0-9]{2}\z"))
            throw new DeviceException(DeviceError.Invalid, "Ingresá un ID con formato esp32-botania-XX, del 01 al 99.");
        return normalized;
    }
}
