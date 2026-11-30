using System.Text.Json;
using System.Text.Json.Nodes;
using BotanIA.Application.Devices;

namespace BotanIA.Application.Tests.Devices;

public sealed class DeviceProtocolTests
{
    private const string ExternalId = "esp32-botania-01";
    private static readonly Guid Boot = Guid.Parse("9a16bdad-557f-4209-89b4-c5562df43e2a");
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-21T15:00:00Z");

    private static JsonObject Payload() => JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "device-telemetry.json")))!.AsObject();

    private static DeviceState State()
    {
        var c = DeviceProtocol.ParseConfiguration(Payload().ToJsonString(), ExternalId);
        return new(Boot, c.Settings, Now, Now, [], null, null, false, false, "manual", false);
    }
    private static DeviceSettingsRequest Request(DeviceSettingsPatch patch) => new(Boot, 7, 3, patch);

    [Fact]
    public void FourIndependentChannelsAndCompleteCalibrationDocumentArePreserved()
    {
        var report = DeviceProtocol.ParseTelemetry(Payload().ToJsonString(), ExternalId);
        Assert.Equal(new decimal?[] { 40, 41, 42, 43 }, report.Soil.Select(s => s.Percent));
        Assert.Equal(70m, report.TankPercent);
        Assert.True(report.Configuration.Document.GetProperty("config").TryGetProperty("soilCalibration", out _));
    }

    [Fact]
    public void StaleSamplesAndInvalidChannelsNeverReuseAPercentage()
    {
        var p = Payload(); p["sampleAgeMs"] = 6000;
        var stale = DeviceProtocol.ParseTelemetry(p.ToJsonString(), ExternalId);
        Assert.All(stale.Soil, s => { Assert.False(s.Valid); Assert.Null(s.Percent); });
        Assert.Null(stale.TankPercent);
        p = Payload(); p["readings"]!["soil"]![1]!["valid"] = false;
        Assert.Null(DeviceProtocol.ParseTelemetry(p.ToJsonString(), ExternalId).Soil[1].Percent);
    }

    [Fact]
    public void WateringConfigurationAndRetryRuntimeComeFromTheActualReportedDocument()
    {
        var p=Payload();var c=p["config"]!;
        c["automatic"]=false;c["armed"]=true;c["tankCalibrated"]=true;
        c["profile"]=new System.Text.Json.Nodes.JsonObject {
            ["configured"]=true,["species"]="Perfil de riego",["soilMin"]=30,["soilMax"]=75,
            ["pulseMs"]=2000,["restMs"]=10000,["pumpPlant"]=0
        };
        p["bootComplete"]=true;p["hardwarePumpVerified"]=true;p["wateringStatus"]="blocked";
        p["wateringCode"]="tank_low";p["retryAvailable"]=true;p["retryDurationMs"]=1300;p["cooldownMs"]=1000;
        var report=DeviceProtocol.ParseTelemetry(p.ToJsonString(),ExternalId);
        Assert.True(report.Configuration.Settings.Watering!.Armed);
        Assert.Equal(10000,report.Configuration.Settings.Watering.RestMs);
        Assert.True(report.Watering!.RetryAvailable);Assert.Equal(1300,report.Watering.RetryDurationMs);
        Assert.Equal(1000,report.Watering.CooldownMs);
        p["wateringStatus"]="made_up";
        Assert.Throws<DeviceException>(()=>DeviceProtocol.ParseTelemetry(p.ToJsonString(),ExternalId));
    }

    [Fact]
    public void DisabledChannelsCannotPublishSamplesEvenIfTheirSensorReportsAValue()
    {
        var p = Payload(); p["config"]!["enabled"] = new JsonArray(false,true,false,true);
        var report = DeviceProtocol.ParseTelemetry(p.ToJsonString(), ExternalId);
        Assert.Equal(new[] {false,true,false,true}, report.Configuration.Settings.Enabled);
        Assert.Equal(new decimal?[] {null,41,null,43}, report.Soil.Select(s => s.Percent));
        Assert.False(report.Soil[0].Valid);
        p["config"]!["enabled"] = new JsonArray(true);
        Assert.Throws<DeviceException>(() => DeviceProtocol.ParseConfiguration(p.ToJsonString(), ExternalId));
    }

    [Fact]
    public void DuplicatedChannelsWrongIdentityAndInvalidValuesAreRejected()
    {
        var p = Payload(); p["readings"]!["soil"]![1]!["channel"] = 0;
        Assert.Throws<DeviceException>(() => DeviceProtocol.ParseTelemetry(p.ToJsonString(), ExternalId));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ParseConfiguration(Payload().ToJsonString(), "another-device"));
        p = Payload(); p["readings"]!["soil"]![2]!["percent"] = 101;
        Assert.Throws<DeviceException>(() => DeviceProtocol.ParseTelemetry(p.ToJsonString(), ExternalId));
        p = Payload(); p["config"]!["names"]![0] = new string('á', 13);
        Assert.Throws<DeviceException>(() => DeviceProtocol.ParseConfiguration(p.ToJsonString(), ExternalId));
    }

    [Fact]
    public void ZeroBrightnessAndMutedSoundAreActualChangesNotMissingFields()
    {
        var patch = DeviceProtocol.ValidateRequest(State(), Request(new(LedBrightness: 0, Buzzer: false)), Now);
        Assert.Equal(0, patch.GetProperty("ledBrightness").GetInt32());
        Assert.False(patch.GetProperty("buzzer").GetBoolean());
        Assert.False(patch.TryGetProperty("logoColor", out _));
    }

    [Fact]
    public void StaleOfflineServiceStorageFaultRevisionAndBootConflictsAreRejected()
    {
        var request = Request(new(ScreenBrightness: 80)); var state = State();
        foreach (var bad in new[] { state with { TelemetryAt = null }, state with { TelemetryAt = Now.AddSeconds(-16) },
            state with { Service = true }, state with { PersistenceFault = true }, state with { BootId = Guid.NewGuid() },
            state with { Settings = state.Settings with { Revision = 4 } } })
            Assert.Equal(DeviceError.Conflict, Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateRequest(bad, request, Now)).Error);
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateRequest(state, Request(new(ScreenBrightness: 0)), Now));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateRequest(state, Request(new()), Now));
    }

    [Fact]
    public void AcknowledgementMustMatchIdBootAndNextRevision()
    {
        string Ack(string id, Guid boot, int revision, bool applied = true) => JsonSerializer.Serialize(new
            { version = 2, id, bootId = boot, epoch = 7, revision, applied, reason = "revision_conflict" });
        var request = Request(new(Buzzer: false));
        Assert.Null(DeviceProtocol.ReadAcknowledgement(Ack("other", Boot, 4), "request", request));
        Assert.Null(DeviceProtocol.ReadAcknowledgement(Ack("request", Guid.NewGuid(), 4), "request", request));
        Assert.Null(DeviceProtocol.ReadAcknowledgement(Ack("request", Boot, 3), "request", request));
        Assert.Equal(4u, DeviceProtocol.ReadAcknowledgement(Ack("request", Boot, 4), "request", request)!.Revision);
        Assert.Throws<DeviceException>(() => DeviceProtocol.ReadAcknowledgement(Ack("request", Boot, 3, false), "request", request));
    }
}
