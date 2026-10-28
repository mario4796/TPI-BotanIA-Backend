using System.Text.Json;

namespace BotanIA.Application.Devices;

public static class TelemetryValidator
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 8,
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow
    };

    public static ValidatedTelemetry Parse(string payload, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > 8192) throw Invalid();
        TelemetryEnvelope message;
        try { message = JsonSerializer.Deserialize<TelemetryEnvelope>(payload, Json) ?? throw Invalid(); }
        catch (JsonException) { throw Invalid(); }
        if (message.Version != 1 || message.BootId == Guid.Empty || message.Sequence < 0 || message.Readings is null
            || message.ObservedAt.Offset != TimeSpan.Zero || message.ObservedAt < now.AddHours(-24)
            || message.ObservedAt > now.AddMinutes(5) || message.FirmwareVersion?.Length > 64
            || message.Rssi is < -127 or > 0 || message.LedBrightness is < 5 or > 50) throw Invalid();
        var r = message.Readings;
        if (r.SoilAdc is < 0 or > 4095 || r.LightAdc is < 0 or > 4095) throw Invalid();
        var values = new List<TelemetrySample>();
        Add(values, "temperature", r.Temperature, -40, 85);
        Add(values, "air_humidity", r.AirHumidity, 0, 100);
        Add(values, "soil_moisture", r.SoilMoisture, 0, 100);
        Add(values, "light", r.Light, 0, 100);
        // Los canales desconectados se omiten; el payload conserva los null.
        return new(message, values, JsonDocument.Parse(payload));
    }

    public static DeviceStatusEnvelope ParseStatus(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > 1024) throw Invalid();
        try
        {
            var status = JsonSerializer.Deserialize<DeviceStatusEnvelope>(payload, Json);
            if (status is null || status.Version != 1 || status.BootId == Guid.Empty || status.Status is not ("online" or "offline")) throw Invalid();
            return status;
        }
        catch (JsonException) { throw Invalid(); }
    }

    private static void Add(List<TelemetrySample> samples, string key, decimal? value, decimal min, decimal max)
    {
        if (value is null) return;
        // Se conserva el valor fuera de rango para diagnostico, nunca como lectura valida.
        samples.Add(new(key, value.Value, value < min || value > max ? "invalid" : "valid"));
        if (value.Value < -9999999999m || value.Value > 9999999999m) throw Invalid();
    }
    private static DeviceException Invalid() => new(DeviceError.Invalid, "Mensaje MQTT invalido.");
}
