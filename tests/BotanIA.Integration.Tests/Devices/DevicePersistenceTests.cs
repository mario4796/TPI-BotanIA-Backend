using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;

namespace BotanIA.Integration.Tests.Devices;

// Se habilitan explicitamente para no usar nunca una base de desarrollo compartida.
public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOTANIA_TEST_CONTAINERS") != "1")
            Skip = "Requiere Docker y BOTANIA_TEST_CONTAINERS=1 (PostgreSQL aislado).";
    }
}

public sealed class DeviceDatabase : IAsyncLifetime
{
    private PostgreSqlContainer? container;
    public async Task InitializeAsync()
    {
        if (Environment.GetEnvironmentVariable("BOTANIA_TEST_CONTAINERS") != "1") return;
        container = new PostgreSqlBuilder("postgres:17-alpine").Build();
        await container.StartAsync();
        await using var db = Open();
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Sql", "01-create-schema.sql")));
        // El incremental es repetible, tambien despues del script de creacion completo.
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Sql", "04-device-activation.sql")));
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Sql", "02-device-monitoring.sql")));
    }
    public BotanIADbContext Open() => new(new DbContextOptionsBuilder<BotanIADbContext>()
        .UseNpgsql(container!.GetConnectionString()).UseSnakeCaseNamingConvention().Options);
    public DeviceStore Store(BotanIADbContext db) => new(db, Options.Create(new MqttOptions()));
    public async Task DisposeAsync() { if (container is not null) await container.DisposeAsync(); }
}

public sealed class DevicePersistenceTests(DeviceDatabase database) : IClassFixture<DeviceDatabase>
{
    // PostgreSQL persiste microsegundos; evitar comparaciones con ticks submicrosegundo.
    private static readonly DateTimeOffset Now = new(DateTimeOffset.UtcNow.UtcTicks / 10 * 10, TimeSpan.Zero);

    private async Task<(Guid Owner, Guid Location, DeviceDto Device)> Register(string? external = null)
    {
        await using var db = database.Open();
        var owner = new AppUser { Email = Guid.NewGuid() + "@test.invalid", PasswordHash = "test-hash", DisplayName = "Test", PlanTier = "premium" };
        var location = new Location { OwnerUserId = owner.Id, Name = "Patio", ProvinceGeorefId = "02", Province = "Buenos Aires",
            LocalityGeorefId = "02001", City = "Buenos Aires", Latitude = -34, Longitude = -58 };
        db.Users.Add(owner); db.Locations.Add(location);
        await db.SaveChangesAsync();
        var id = external ?? "esp32-" + Guid.NewGuid().ToString("N");
        var device = await database.Store(db).RegisterAsync(owner.Id, new(id, "Maceta", location.Id, null), Now, default);
        return (owner.Id, location.Id, device);
    }
    private static ValidatedTelemetry Telemetry(Guid boot, long sequence, DateTimeOffset at, decimal? temperature = 22) =>
        TelemetryValidator.Parse(JsonSerializer.Serialize(new TelemetryEnvelope(1, boot, sequence, at, "test", -60,
            new(temperature, 50, 40, 60, 2000, 1000)), new JsonSerializerOptions(JsonSerializerDefaults.Web)), Now);

    [DockerFact]
    public async Task ConcurrentDuplicate_ProducesOneMessageAndOneSetOfReadings()
    {
        var (_, _, device) = await Register(); var boot = Guid.NewGuid();
        async Task<DeviceEvent?> Ingest()
        {
            await using var db = database.Open();
            var message = Telemetry(boot, 1, Now);
            using (message.RawPayload) return await database.Store(db).IngestAsync(device.ExternalId, message, Now, default);
        }
        var results = await Task.WhenAll(Ingest(), Ingest());
        Assert.Single(results, r => r is not null);
        await using var check = database.Open();
        Assert.Equal(1, await check.DeviceTelemetryMessages.CountAsync(m => m.DeviceId == device.Id));
        var sensorIds = device.Sensors.Select(s => s.Id).ToArray();
        Assert.Equal(4, await check.SensorReadings.CountAsync(r => sensorIds.Contains(r.DeviceSensorId)));
    }

    [DockerFact]
    public async Task NullSensor_IsUnavailable_AndOldBootLwtCannotDisconnectCurrentBoot()
    {
        var (owner, _, device) = await Register(); var boot = Guid.NewGuid();
        await using var db = database.Open(); var store = database.Store(db);
        var first = Telemetry(boot, 1, Now.AddSeconds(-15));
        using (first.RawPayload) await store.IngestAsync(device.ExternalId, first, Now, default);
        var second = Telemetry(boot, 2, Now, null);
        using (second.RawPayload) await store.IngestAsync(device.ExternalId, second, Now, default);
        Assert.Null(await store.StatusAsync(device.ExternalId, new(1, Guid.NewGuid(), "offline"), Now, default));
        var latest = await store.GetAsync(owner, device.Id, default);
        Assert.Equal("online", latest!.Status);
        Assert.False(latest.Sensors.Single(s => s.SensorKey == "temperature").Available);
        Assert.Equal(22, latest.Sensors.Single(s => s.SensorKey == "temperature").Value);
        await store.StatusAsync(device.ExternalId, new(1, boot, "offline"), Now, default);
        Assert.Equal("offline", (await store.GetAsync(owner, device.Id, default))!.Status);
    }

    [DockerFact]
    public async Task DelayedTelemetry_DoesNotReviveOfflineDevice()
    {
        var (owner, _, device) = await Register();
        await using var db = database.Open(); var store = database.Store(db);
        var message = Telemetry(Guid.NewGuid(), 1, Now.AddMinutes(-10));
        using (message.RawPayload) await store.IngestAsync(device.ExternalId, message, Now, default);
        var result = await store.GetAsync(owner, device.Id, default);
        Assert.NotEqual("online", result!.Status); Assert.Null(result.LastSeenAt);
    }

    [DockerFact]
    public async Task DuplicateIdIsRejected_AndForeignOwnerCannotReadOrMoveDevice()
    {
        var (owner, location, device) = await Register();
        await using var db = database.Open(); var store = database.Store(db);
        await Assert.ThrowsAsync<DeviceException>(() => store.RegisterAsync(owner,
            new(device.ExternalId, "Otro", location, null), Now, default));
        Assert.Null(await store.GetAsync(Guid.NewGuid(), device.Id, default));
        var ex = await Assert.ThrowsAsync<DeviceException>(() => store.UpdateAsync(Guid.NewGuid(), device.Id,
            new("Otro", location, null), Now, default));
        Assert.Equal(DeviceError.NotFound, ex.Error);
    }

    [DockerFact]
    public async Task PlantHistory_RespectsAssignmentIntervals_AndRetirementKeepsReadings()
    {
        var (owner, location, device) = await Register();
        await using var db = database.Open(); var store = database.Store(db);
        var a = new Plant { OwnerUserId = owner, LocationId = location, Name = "A" };
        var b = new Plant { OwnerUserId = owner, LocationId = location, Name = "B" };
        db.Plants.AddRange(a, b); await db.SaveChangesAsync();
        await store.AssignAsync(owner, device.Id, a.Id, Now.AddHours(-2), default);
        await store.AssignAsync(owner, device.Id, b.Id, Now.AddHours(-1), default);
        var boot = Guid.NewGuid();
        var first = Telemetry(boot, 1, Now.AddMinutes(-90));
        using (first.RawPayload) await store.IngestAsync(device.ExternalId, first, Now, default);
        var second = Telemetry(boot, 2, Now.AddMinutes(-30));
        using (second.RawPayload) await store.IngestAsync(device.ExternalId, second, Now, default);
        var historyA = await store.HistoryAsync(owner, null, a.Id, null, Now.AddHours(-3), Now, null, 200, default);
        Assert.Equal(4, historyA.Items.Count); Assert.All(historyA.Items, r => Assert.Equal(Now.AddMinutes(-90), r.ObservedAt));
        var historyB = await store.HistoryAsync(owner, null, b.Id, null, Now.AddHours(-3), Now, null, 200, default);
        Assert.Equal(4, historyB.Items.Count);
        await store.RetireAsync(owner, device.Id, Now, default);
        Assert.Null(await store.GetAsync(owner, device.Id, default));
        var preserved = await store.HistoryAsync(owner, device.Id, null, null, Now.AddHours(-3), Now, null, 200, default);
        Assert.Equal(8, preserved.Items.Count);
    }
}
