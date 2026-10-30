using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Persistence.Migrations;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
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
        // Los incrementales son repetibles incluso sobre el esquema completo.
        foreach (Migration migration in new Migration[] { new DeviceMonitoring(), new DeviceActivation() })
        {
            foreach (var operation in migration.UpOperations.Cast<SqlOperation>())
                await db.Database.ExecuteSqlRawAsync(operation.Sql);
        }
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
    public async Task PlantCanHaveOnlyOneDevice_AndIsReleasedByReassignmentAndRetirement()
    {
        var (owner, location, first) = await Register();
        await using var db = database.Open();
        var store = database.Store(db);
        var a = new Plant { OwnerUserId = owner, LocationId = location, Name = "A" };
        var b = new Plant { OwnerUserId = owner, LocationId = location, Name = "B" };
        db.Plants.AddRange(a, b);
        await db.SaveChangesAsync();
        await store.AssignAsync(owner, first.Id, a.Id, Now, default);
        var second = await store.RegisterAsync(owner,
            new("esp32-" + Guid.NewGuid().ToString("N"), "Segundo", location, null), Now, default);
        var conflict = await Assert.ThrowsAsync<DeviceException>(() => store.AssignAsync(owner, second.Id, a.Id, Now, default));
        Assert.Equal(DeviceError.Conflict, conflict.Error);
        var thirdId = "esp32-" + Guid.NewGuid().ToString("N");
        var duplicate = await Assert.ThrowsAsync<DeviceException>(() => store.RegisterAsync(owner,
            new(thirdId, "Tercero", location, null, a.Id), Now, default));
        Assert.Equal(DeviceError.Conflict, duplicate.Error);
        await store.AssignAsync(owner, first.Id, b.Id, Now.AddSeconds(1), default);
        await store.AssignAsync(owner, second.Id, a.Id, Now.AddSeconds(2), default);
        await store.RetireAsync(owner, second.Id, Now.AddSeconds(3), default);
        var third = await store.RegisterAsync(owner,
            new(thirdId, "Tercero", location, null, a.Id), Now.AddSeconds(4), default);
        Assert.Equal(a.Id, third.PlantId);
        Assert.Equal(b.Id, (await store.GetAsync(owner, first.Id, default))!.PlantId);
        Assert.Equal(1, await db.DevicePlantAssignments.CountAsync(x => x.PlantId == a.Id && x.UnassignedAt == null));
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

    [DockerFact]
    public async Task ActiveDevice_LookupReportsRegisteredAndPreservesTheDevice()
    {
        var (owner, location, device) = await Register();
        await using var db = database.Open();
        var store = database.Store(db);
        Assert.True((await store.LookupAsync(owner, device.ExternalId, default)).AlreadyRegistered);
        Assert.True((await store.LookupAsync(Guid.NewGuid(), device.ExternalId, default)).AlreadyRegistered);
        var unchanged = await store.GetAsync(owner, device.Id, default);
        Assert.Equal(device.PlantId, unchanged!.PlantId);
        Assert.Equal(device.LocationId, unchanged.LocationId);
    }

    [DockerFact]
    public async Task RetiredDevice_CanBeRegisteredAgainWithoutDuplicatingSensorsOrLosingHistory()
    {
        var (owner, location, device) = await Register();
        await using var db = database.Open(); var store = database.Store(db);
        var boot = Guid.NewGuid();
        var first = Telemetry(boot, 1, Now);
        using (first.RawPayload) await store.IngestAsync(device.ExternalId, first, Now, default);
        await store.RetireAsync(owner, device.Id, Now.AddSeconds(1), default);
        Assert.Equal(device.ExternalId, (await store.LookupAsync(owner, device.ExternalId, default)).ExternalId);
        Assert.False((await store.LookupAsync(owner, device.ExternalId, default)).AlreadyRegistered);
        var restored = await store.RegisterAsync(owner,
            new(device.ExternalId, "Equipo reactivado", location, null), Now.AddSeconds(2), default);
        Assert.Equal(device.Id, restored.Id);
        Assert.Equal("Equipo reactivado", restored.Name);
        Assert.Equal("provisioning", restored.Status);
        Assert.Null(restored.LastSeenAt);
        Assert.All(restored.Sensors, sensor => Assert.False(sensor.Available));
        Assert.Equal(device.Sensors.Select(s => s.Id).Order(), restored.Sensors.Select(s => s.Id).Order());
        Assert.Equal(4, await db.DeviceSensors.CountAsync(s => s.DeviceId == device.Id));
        var history = await store.HistoryAsync(owner, device.Id, null, null, Now.AddMinutes(-1), Now.AddMinutes(1), null, 200, default);
        Assert.Equal(4, history.Items.Count);
        var next = Telemetry(boot, 2, Now.AddSeconds(3));
        using (next.RawPayload) await store.IngestAsync(device.ExternalId, next, Now.AddSeconds(3), default);
        var current = await store.GetAsync(owner, device.Id, default);
        Assert.Equal("online", current!.Status);
        Assert.All(current.Sensors, sensor => Assert.True(sensor.Available));
        await Assert.ThrowsAsync<DeviceException>(() => store.RegisterAsync(owner,
            new(device.ExternalId, "Duplicado", location, null), Now.AddSeconds(4), default));
    }

    [DockerFact]
    public async Task RetiredDevice_CannotBeClaimedByAnotherAccount()
    {
        var (owner, location, device) = await Register();
        await using var db = database.Open(); var store = database.Store(db);
        await store.RetireAsync(owner, device.Id, Now, default);
        var other = Guid.NewGuid();
        Assert.True((await store.LookupAsync(other, device.ExternalId, default)).AlreadyRegistered);
        var error = await Assert.ThrowsAsync<DeviceException>(() => store.RegisterAsync(other,
            new(device.ExternalId, "Otro", location, null), Now.AddSeconds(1), default));
        Assert.Equal(DeviceError.Conflict, error.Error);
        Assert.Null(await store.GetAsync(other, device.Id, default));
    }
}
