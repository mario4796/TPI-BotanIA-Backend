using System.Text;
using System.Text.Json;
using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Devices;

public sealed class DevicePlantNamesTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-22T15:00:00Z");
    private static readonly Guid Owner = Guid.NewGuid();
    private static DeviceDto Device()
    {
        var settings = new DeviceSettings(7, 3, 20, 16, 28, 0x00bca8, 1, true, 60,
            ["Planta 1", "Planta 2", "Planta 3", "Planta 4"]);
        return new(Guid.NewGuid(), "esp32-botania-01", "Equipo", null, null, Guid.NewGuid(), null, null,
            "online", Now, -60, [], new(Guid.NewGuid(), settings, Now, Now, [], null, null, false, false, "manual", false),
            [new(2, Guid.NewGuid(), "Menta")]);
    }

    [Fact]
    public void DesiredNamesFollowTheirPhysicalSlotsAndEmptySlotsUseDefaults()
    {
        var device = Device(); var names = DevicePlantNames.Describe(device);
        Assert.Equal(new[] { "Planta 1", "Planta 2", "Menta", "Planta 4" }, names.LcdNames);
        Assert.Equal(new[] { false, false, true, false }, names.Enabled);
        Assert.True(names.Pending);
        Assert.Equal("Menta", device.Assignments![0].PlantName);
        Assert.False(DevicePlantNames.Describe(device with
        { State = device.State! with { Settings = device.State.Settings with { Names = names.LcdNames.ToArray(), Enabled = names.Enabled.ToArray() } } }).Pending);
    }

    [Theory]
    [InlineData("  Albahaca  ", "Albahaca")]
    [InlineData("Menta\r\n", "Menta")]
    [InlineData("Árbol de limón", "Árbol de limón")]
    [InlineData("", "Planta 3")]
    [InlineData("\0\n", "Planta 3")]
    public void LabelsAreSafeWithoutChangingTheStoredPlantName(string input, string expected)
        => Assert.Equal(expected, DevicePlantNames.Label(input, 2));

    [Fact]
    public void LongUtf8NamesAreAbbreviatedWithoutCuttingTextElements()
    {
        var text = string.Concat(Enumerable.Repeat("e\u0301", 12));
        var label = DevicePlantNames.Label(text, 0);
        Assert.Equal(string.Concat(Enumerable.Repeat("e\u0301", 7)) + "…", label);
        Assert.True(Encoding.UTF8.GetByteCount(label) <= 24);
        Assert.Equal("Planta 1", DevicePlantNames.Label("👨‍👩‍👧‍👦", 0));
    }

    [Fact]
    public void NamePatchesCarryNamesAndActivationAndStillRequireFreshMatchingRevision()
    {
        var device = Device(); var state = device.State!;
        var request = new DeviceSettingsRequest(state.BootId, 7, 3, new());
        var names = DevicePlantNames.Describe(device).LcdNames.ToArray();
        var patch = DeviceProtocol.ValidateNames(state, request, names, Now);
        Assert.Equal(new[] { "names", "enabled" }, patch.EnumerateObject().Select(p => p.Name));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateNames(state, request, names, Now, [true]));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DeviceSettingsPatch>("{\"enabled\":[true,false,false,false]}", new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateNames(state, request with { ExpectedRevision = 2 }, names, Now));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateNames(state with { TelemetryAt = Now.AddSeconds(-16) }, request, names, Now));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateNames(state, request, ["one"], Now));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateNames(state, request, [new string('á', 13), "2", "3", "4"], Now));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DeviceSettingsPatch>("{\"names\":[\"one\"]}", new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    [Fact]
    public async Task SynchronizationWaitsForReportedNamesRatherThanMarkingAnAckAsConfirmed()
    {
        var device = Device(); var store = new Mock<IDeviceStore>(MockBehavior.Strict);
        var remote = new Mock<IDeviceNames>(MockBehavior.Strict); var users = Users();
        store.Setup(s => s.GetAsync(Owner, device.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => device);
        var desired = DevicePlantNames.Describe(device).LcdNames.ToArray();
        remote.Setup(r => r.SetNamesAsync(device.ExternalId, device.State!, It.Is<string[]>(n => n.SequenceEqual(desired)), It.Is<bool[]>(e => e.SequenceEqual(new[] {false,false,true,false})), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceSettingsResult("ack", 7, 4));
        var service = new DeviceNameSynchronizer(store.Object, remote.Object, users.Object, new Clock());
        Assert.True(await service.SynchronizeAsync(Owner, device.Id, default));
        Assert.True(DevicePlantNames.Describe(device).Pending);
        device = device with { State = device.State! with { Settings = device.State.Settings with { Names = desired, Enabled = [false, false, true, false], Revision = 4 } } };
        // Reconstructing the synchronizer models an API restart: desired names
        // come from persisted assignments, not an in-memory pending-command flag.
        service = new(store.Object, remote.Object, users.Object, new Clock());
        Assert.False(await service.SynchronizeAsync(Owner, device.Id, default));
        remote.Verify(r => r.SetNamesAsync(It.IsAny<string>(), It.IsAny<DeviceState>(), It.IsAny<string[]>(), It.IsAny<bool[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("offline")] [InlineData("service")] [InlineData("fault")] [InlineData("stale")] [InlineData("future")]
    public async Task UnavailableDevicesKeepTheAssignmentWithoutSendingCommands(string condition)
    {
        var device = Device();
        device = condition switch
        {
            "offline" => device with { Status = "offline" },
            "service" => device with { State = device.State! with { Service = true } },
            "fault" => device with { State = device.State! with { PersistenceFault = true } },
            "stale" => device with { State = device.State! with { TelemetryAt = Now.AddSeconds(-16) } },
            _ => device with { State = device.State! with { TelemetryAt = Now.AddMinutes(1) } }
        };
        var store = new Mock<IDeviceStore>(); var remote = new Mock<IDeviceNames>(MockBehavior.Strict);
        store.Setup(s => s.GetAsync(Owner, device.Id, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        var service = new DeviceNameSynchronizer(store.Object, remote.Object, Users().Object, new Clock());
        Assert.False(await service.SynchronizeAsync(Owner, device.Id, default));
        Assert.True(DevicePlantNames.Describe(device).Pending);
        remote.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task LatestAssignmentAndRenameReplaceOldDesiredNamesAfterReconnection()
    {
        var device = Device(); var store = new Mock<IDeviceStore>(); var remote = new Mock<IDeviceNames>();
        device = device with { Assignments = [new(0, Guid.NewGuid(), "Albahaca nueva")] };
        store.Setup(s => s.GetAsync(Owner, device.Id, It.IsAny<CancellationToken>())).ReturnsAsync(device);
        var service = new DeviceNameSynchronizer(store.Object, remote.Object, Users().Object, new Clock());
        await service.SynchronizeAsync(Owner, device.Id, default);
        remote.Verify(r => r.SetNamesAsync(device.ExternalId, device.State!, It.Is<string[]>(n =>
            n.SequenceEqual(new[] { "Albahaca nueva", "Planta 2", "Planta 3", "Planta 4" })), It.Is<bool[]>(e => e.SequenceEqual(new[] {true,false,false,false})), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DisabledOwnerCannotTriggerNameSynchronization()
    {
        var users = Users(); users.Setup(u => u.GetByIdAsync(Owner, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { Id = Owner, DisabledAt = Now });
        var store = new Mock<IDeviceStore>(MockBehavior.Strict); var remote = new Mock<IDeviceNames>(MockBehavior.Strict);
        var service = new DeviceNameSynchronizer(store.Object, remote.Object, users.Object, new Clock());
        Assert.False(await service.SynchronizeAsync(Owner, Guid.NewGuid(), default));
        store.VerifyNoOtherCalls(); remote.VerifyNoOtherCalls();
    }

    [Fact]
    public void ActivationIsExplicitEvenWhenAnAssignedPlantHasTheDefaultLabel()
    {
        var device = Device() with { Assignments = [new(0, Guid.NewGuid(), "Planta 1")] };
        device = device with { State = device.State! with { Settings = device.State.Settings with { Enabled = [false,false,false,false] } } };
        Assert.True(DevicePlantNames.Describe(device).Pending);
        Assert.Equal(new[] {true,false,false,false}, DevicePlantNames.Describe(device).Enabled);
        device = device with { Assignments = [] };
        Assert.False(DevicePlantNames.Describe(device).Pending);
        device = device with { State = device.State! with { Settings = device.State.Settings with { Enabled = [true,false,false,false] } } };
        Assert.True(DevicePlantNames.Describe(device).Pending);
    }

    private static Mock<IAppUserRepository> Users()
    {
        var users = new Mock<IAppUserRepository>();
        users.Setup(u => u.GetByIdAsync(Owner, It.IsAny<CancellationToken>())).ReturnsAsync(new AppUser { Id = Owner });
        return users;
    }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
}
