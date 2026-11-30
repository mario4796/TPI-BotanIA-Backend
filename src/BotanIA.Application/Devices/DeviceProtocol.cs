using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BotanIA.Application.Devices;

public sealed record ReportedConfiguration(Guid BootId, DeviceSettings Settings, JsonElement Document);
public sealed record DeviceTelemetry(ReportedConfiguration Configuration, long Sequence, uint UptimeMs,
    IReadOnlyList<SoilChannel> Soil, decimal? TankPercent, decimal? DistanceCm,
    bool Service, bool Pump, string PumpReason, bool PersistenceFault,
    DateTimeOffset ObservedAt, string FirmwareVersion, int Rssi, int PumpPlant,
    decimal? Temperature, decimal? AirHumidity, decimal? Light, DeviceWateringRuntime? Watering = null);

public static class DeviceProtocol
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web)
    { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public static ReportedConfiguration ParseConfiguration(string payload, string externalId)
    {
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > 8192) throw Invalid();
        try
        {
            using var json = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 12 });
            var root = json.RootElement;
            if (root.GetProperty("version").GetInt32() != 2 || root.GetProperty("deviceId").GetString() != externalId)
                throw Invalid();
            var boot = root.GetProperty("bootId").GetGuid();
            if (boot == Guid.Empty) throw Invalid();
            var c = root.GetProperty("config");
            var names = c.GetProperty("names").EnumerateArray().Select(n => n.GetString() ?? "").ToArray();
            if (names.Length != 4 || names.Any(n => n.Length == 0 || Encoding.UTF8.GetByteCount(n) > 24 || n.Any(char.IsControl)))
                throw Invalid();
            bool[]? enabled = c.TryGetProperty("enabled", out var active)
                ? active.EnumerateArray().Select(e => e.GetBoolean()).ToArray() : null;
            if (enabled is not null && enabled.Length != 4) throw Invalid();
            DeviceWateringSettings? watering=null;
            if(c.TryGetProperty("profile",out var profile)) {
                watering=new(c.GetProperty("automatic").GetBoolean(),c.GetProperty("armed").GetBoolean(),
                    profile.GetProperty("configured").GetBoolean(),Integer(c,"pumpPlant",0,3),
                    Integer(profile,"soilMin",5,85),Integer(profile,"soilMax",10,100),Integer(profile,"pulseMs",200,10000),
                    Integer(profile,"restMs",10000,3600000),c.TryGetProperty("tankCalibrated",out var tankCal)&&tankCal.GetBoolean());
                if(watering.SoilMin+3>=watering.SoilMax) throw Invalid();
            }
            var settings = new DeviceSettings(c.GetProperty("epoch").GetUInt32(), c.GetProperty("revision").GetUInt32(),
                Integer(c, "ledBrightness", 0, 50), Integer(c, "logoBrightness", 0, 50),
                Integer(c, "screenBrightness", 5, 100), Integer(c, "logoColor", 0, 0xffffff),
                Integer(c, "logoEffect", 0, 3), c.GetProperty("buzzer").GetBoolean(), Integer(c, "dimSec", 10, 3600), names, enabled, watering);
            // Persist the complete configuration, not just editable web fields.
            var document = JsonSerializer.SerializeToElement(new { version = 2, deviceId = externalId, bootId = boot, config = c });
            return new(boot, settings, document);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        { throw Invalid(); }
    }

    public static DeviceTelemetry ParseTelemetry(string payload, string externalId)
    {
        var config = ParseConfiguration(payload, externalId);
        try
        {
            using var json = JsonDocument.Parse(payload, new JsonDocumentOptions { MaxDepth = 12 });
            var root = json.RootElement;
            var sequence = root.GetProperty("sequence").GetInt64();
            if (sequence < 0) throw Invalid();
            bool fresh = root.GetProperty("sampleAgeMs").GetUInt32() <= 3000;
            var readings = root.GetProperty("readings");
            var soils = readings.GetProperty("soil").EnumerateArray().Select(s =>
            {
                int channel = Integer(s, "channel", 0, 3), raw = Integer(s, "raw", 0, 4095);
                bool calibrated = s.GetProperty("calibrated").GetBoolean(), valid = s.GetProperty("valid").GetBoolean();
                var percent = OptionalNumber(s, "percent", 0, 100);
                if (valid && (!calibrated || percent is null)) throw Invalid();
                valid &= config.Settings.Enabled?[channel] ?? true;
                return new SoilChannel(channel, config.Settings.Names[channel], raw, calibrated, valid && fresh,
                    valid && fresh ? percent : null);
            }).OrderBy(s => s.Channel).ToArray();
            if (soils.Length != 4 || soils.Select(s => s.Channel).Distinct().Count() != 4) throw Invalid();
            var tank = OptionalNumber(readings, "tankPercent", 0, 100);
            var distance = OptionalNumber(readings, "distanceCm", 0, 1000);
            string reason = root.GetProperty("pumpReason").GetString() ?? "";
            if (reason.Length > 64) throw Invalid();
            DeviceWateringRuntime? watering=null;
            if(root.TryGetProperty("bootComplete",out var ready)) {
                var status=root.GetProperty("wateringStatus").GetString()??"";
                var code=root.GetProperty("wateringCode").GetString()??"";
                if(status is not("idle" or "running" or "blocked" or "interrupted" or "completed" or "cancelled")||code.Length>31) throw Invalid();
                watering=new(ready.GetBoolean(),root.GetProperty("hardwarePumpVerified").GetBoolean(),status,code,
                    root.GetProperty("retryAvailable").GetBoolean(),Integer(root,"retryDurationMs",0,10000),Integer(root,"cooldownMs",0,3600000));
            }
            return new(config, sequence, root.GetProperty("uptimeMs").GetUInt32(), soils,
                fresh ? tank : null, fresh ? distance : null, root.GetProperty("service").GetBoolean(),
                root.GetProperty("pump").GetBoolean(), reason, root.GetProperty("persistenceFault").GetBoolean(),
                root.GetProperty("observedAt").GetDateTimeOffset(), Firmware(root), Integer(root, "rssi", -127, 0),
                Integer(root.GetProperty("config"), "pumpPlant", 0, 3),
                fresh ? OptionalNumber(readings, "temperature", -40, 85) : null,
                fresh ? OptionalNumber(readings, "airHumidity", 0, 100) : null,
                fresh ? OptionalNumber(readings, "light", 0, 100) : null,watering);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException)
        { throw Invalid(); }
    }

    // A single validated document supplies current state and historical samples.
    public static ValidatedTelemetry Parse(string payload, string externalId, DateTimeOffset now)
    {
        var report = ParseTelemetry(payload, externalId);
        if (report.ObservedAt.Offset != TimeSpan.Zero || report.ObservedAt < now.AddHours(-24)
            || report.ObservedAt > now.AddMinutes(5)) throw Invalid();
        var samples = new List<TelemetrySample>();
        void Add(string key, decimal? value) { if (value is not null) samples.Add(new(key, value.Value, "valid")); }
        Add("temperature", report.Temperature); Add("air_humidity", report.AirHumidity);
        Add("light", report.Light);
        // Keep the existing plant history's sensor identity; it follows the channel connected to the pump.
        Add("soil_moisture", report.Soil[report.PumpPlant].Percent);
        foreach (var soil in report.Soil) Add($"soil_moisture_{soil.Channel + 1}", soil.Percent);
        var header = new TelemetryEnvelope(2, report.Configuration.BootId, report.Sequence,
            report.ObservedAt, report.FirmwareVersion, report.Rssi);
        return new(header, samples, JsonDocument.Parse(payload), report);
    }

    public static DeviceStatusEnvelope ParseStatus(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload) || payload.Length > 1024) throw Invalid();
        try
        {
            var status = JsonSerializer.Deserialize<DeviceStatusEnvelope>(payload, Web);
            if (status is null || status.Version != 2 || status.BootId == Guid.Empty || status.Status is not ("online" or "offline")) throw Invalid();
            return status;
        }
        catch (JsonException) { throw Invalid(); }
    }

    private static string Firmware(JsonElement root)
    {
        var value = root.GetProperty("firmwareVersion").GetString();
        return !string.IsNullOrWhiteSpace(value) && value.Length <= 64 ? value : throw Invalid();
    }

    public static JsonElement ValidateRequest(DeviceState state, DeviceSettingsRequest request, DateTimeOffset now)
    {
        ValidateRevision(state, request, now);
        var p = request.Patch;
        if (p is null || p.LedBrightness is < 0 or > 50 || p.LogoBrightness is < 0 or > 50
            || p.ScreenBrightness is < 5 or > 100 || p.LogoColor is < 0 or > 0xffffff
            || p.LogoEffect is < 0 or > 3 || p.DimSec is < 10 or > 3600) throw Invalid();
        var patch = JsonSerializer.SerializeToElement(p, Web);
        if (!patch.EnumerateObject().Any()) throw Invalid();
        return patch;
    }

    public static JsonElement ValidateNames(DeviceState state, DeviceSettingsRequest request, string[] names, DateTimeOffset now, bool[]? enabled = null)
    {
        ValidateRevision(state, request, now);
        if (names.Length != 4 || names.Any(name => string.IsNullOrWhiteSpace(name)
            || Encoding.UTF8.GetByteCount(name) > 24 || name.Any(char.IsControl))) throw Invalid();
        enabled ??= state.Settings.Enabled ?? new bool[4];
        if (enabled.Length != 4) throw Invalid();
        return JsonSerializer.SerializeToElement(new { names, enabled }, Web);
    }

    private static void ValidateRevision(DeviceState state, DeviceSettingsRequest request, DateTimeOffset now)
    {
        if (state.TelemetryAt is null || now - state.TelemetryAt > TimeSpan.FromSeconds(15) || state.Service || state.PersistenceFault)
            throw new DeviceException(DeviceError.Conflict, "El equipo debe estar conectado y fuera del modo servicio para aplicar ajustes.");
        if (request.BootId != state.BootId || request.Epoch != state.Settings.Epoch || request.ExpectedRevision != state.Settings.Revision)
            throw new DeviceException(DeviceError.Conflict, "Los ajustes cambiaron en el equipo. Revisá los valores actuales antes de volver a aplicar.");
    }

    public static DeviceSettingsResult? ReadAcknowledgement(string payload, string id, DeviceSettingsRequest request)
    {
        using var json = JsonDocument.Parse(payload);
        var root = json.RootElement;
        if (root.GetProperty("version").GetInt32() != 2 || root.GetProperty("id").GetString() != id) return null;
        if (!root.GetProperty("applied").GetBoolean())
        {
            string reason = root.TryGetProperty("reason", out var r) ? r.GetString() ?? "" : "";
            throw new DeviceException(DeviceError.Conflict, reason == "revision_conflict"
                ? "Los ajustes cambiaron en el LCD u otra sesión. Revisá los valores actuales y volvé a aplicar."
                : "El equipo rechazó el cambio. Revisá su estado y los ajustes actuales antes de reintentar.");
        }
        if (root.GetProperty("bootId").GetGuid() != request.BootId
            || root.GetProperty("epoch").GetUInt32() != request.Epoch
            || root.GetProperty("revision").GetUInt32() != (ulong)request.ExpectedRevision + 1) return null;
        return new(id, request.Epoch, root.GetProperty("revision").GetUInt32());
    }

    private static int Integer(JsonElement obj, string key, int min, int max)
    {
        int value = obj.GetProperty(key).GetInt32();
        return value >= min && value <= max ? value : throw Invalid();
    }
    private static decimal? OptionalNumber(JsonElement obj, string key, decimal min, decimal max)
    {
        var value = obj.GetProperty(key);
        if (value.ValueKind == JsonValueKind.Null) return null;
        decimal number = value.GetDecimal();
        return number >= min && number <= max ? number : throw Invalid();
    }
    private static DeviceException Invalid() => new(DeviceError.Invalid, "El mensaje o los ajustes del equipo no son válidos.");
}
