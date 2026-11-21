using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Devices;
using Moq;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceSettingsApiTests
{
    [Fact]
    public async Task OldLightingEndpointIsNoLongerExposed()
    {
        using var app = new DeviceApiFactory(); using var client = app.AuthenticatedClient(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/devices/{Guid.NewGuid()}/lighting", new { brightness = 20 })).StatusCode);
        app.Devices.VerifyNoOtherCalls(); app.Settings.VerifyNoOtherCalls();
    }
    [Fact]
    public async Task UnauthenticatedAndOtherOwnersCannotPublishCommands()
    {
        using var app = new DeviceApiFactory(); var id = Guid.NewGuid();
        using var anonymous = app.CreateClient();
        var request = new DeviceSettingsRequest(Guid.NewGuid(), 1, 1, new(Buzzer: false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync($"/api/devices/{id}/settings", request)).StatusCode);
        var user = Guid.NewGuid();
        app.Devices.Setup(d => d.GetAsync(user, id, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.NotFound, "No encontrado"));
        using var authenticated = app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.NotFound, (await authenticated.PutAsJsonAsync($"/api/devices/{id}/settings", request)).StatusCode);
        app.Settings.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SuccessWaitsForActualConfirmationAndReturnsItsRevision()
    {
        using var app = new DeviceApiFactory(); var user = Guid.NewGuid(); var id = Guid.NewGuid();
        var state = new DeviceState(Guid.NewGuid(), new(1, 2, 20, 20, 70, 100, 1, true, 60, ["A", "B", "C", "D"]),
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], null, null, false, false, "manual", false);
        app.Devices.Setup(d => d.GetAsync(user, id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceDto(id, "esp32-botania-01", "Equipo", null, "3.0", Guid.NewGuid(), null, null,
                "online", DateTimeOffset.UtcNow, null, [], state));
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ack = new TaskCompletionSource<DeviceSettingsResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Settings.Setup(s => s.SetAsync("esp32-botania-01", state, It.IsAny<DeviceSettingsRequest>(), It.IsAny<CancellationToken>()))
            .Returns(() => { sent.TrySetResult(); return ack.Task; });
        using var client = app.AuthenticatedClient(user);
        var response = client.PutAsJsonAsync($"/api/devices/{id}/settings", new DeviceSettingsRequest(state.BootId, 1, 2, new(Buzzer: false)));
        await sent.Task.WaitAsync(TimeSpan.FromSeconds(5)); Assert.False(response.IsCompleted);
        ack.SetResult(new("request", 1, 3));
        var result = await response; Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(3u, (await result.Content.ReadFromJsonAsync<DeviceSettingsResult>())!.Revision);
    }

    [Fact]
    public async Task ServiceOnlyFieldsCannotBeSmuggledIntoSettingsPatch()
    {
        using var app = new DeviceApiFactory(); using var client = app.AuthenticatedClient(Guid.NewGuid());
        var result = await client.PutAsJsonAsync($"/api/devices/{Guid.NewGuid()}/settings",
            new { bootId = Guid.NewGuid(), epoch = 1, expectedRevision = 2, patch = new { armed = true } });
        Assert.Equal(HttpStatusCode.BadRequest, result.StatusCode);
        app.Devices.VerifyNoOtherCalls(); app.Settings.VerifyNoOtherCalls();
    }
}
