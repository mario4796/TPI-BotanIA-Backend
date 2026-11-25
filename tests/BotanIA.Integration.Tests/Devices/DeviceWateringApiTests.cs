using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Devices;
using Moq;

namespace BotanIA.Integration.Tests.Devices;
public sealed class DeviceWateringApiTests
{
    [Theory][InlineData("start")][InlineData("retry")]
    public async Task HourLimitRejectionBecomesAHandledConflictResponse(string action) {
        using var app=new DeviceApiFactory();var user=Guid.NewGuid();var id=Guid.NewGuid();
        DeviceDto device=new(id,"esp32-botania-01","Equipo",null,null,Guid.NewGuid(),null,null,"online",DateTimeOffset.UtcNow,-60,[]);
        var request=new DeviceWateringCommand(Guid.NewGuid(),7,3,action=="start"?2000:null);
        var message=DeviceWateringProtocol.Reason("hour_limit");
        app.Devices.Setup(d=>d.GetAsync(user,id,It.IsAny<CancellationToken>())).ReturnsAsync(device);
        app.Watering.Setup(w=>w.CommandAsync(device,action,request,It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.Conflict,message));
        using var client=app.AuthenticatedClient(user);
        var response=await client.PostAsJsonAsync($"/api/devices/{id}/watering/{action}",request);
        Assert.Equal(HttpStatusCode.Conflict,response.StatusCode);
        var problem=await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>();
        Assert.Equal(message,problem!.Title);Assert.Equal(409,problem.Status);
        app.Devices.VerifyAll();app.Watering.VerifyAll();
    }
    [Theory][InlineData("start")][InlineData("stop")][InlineData("retry")]
    public async Task CommandsResolveTheOwnerBeforeSendingToTheDevice(string action) {
        using var app=new DeviceApiFactory();var user=Guid.NewGuid();var id=Guid.NewGuid();
        DeviceDto device=new(id,"esp32-botania-01","Equipo",null,null,Guid.NewGuid(),null,null,"online",DateTimeOffset.UtcNow,-60,[]);
        var request=new DeviceWateringCommand(Guid.NewGuid(),7,3,action=="start"?2000:null);
        app.Devices.Setup(d=>d.GetAsync(user,id,It.IsAny<CancellationToken>())).ReturnsAsync(device);
        app.Watering.Setup(w=>w.CommandAsync(device,action,request,It.IsAny<CancellationToken>())).ReturnsAsync(new DeviceSettingsResult("ack",7,3));
        using var client=app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.OK,(await client.PostAsJsonAsync($"/api/devices/{id}/watering/{action}",request)).StatusCode);
        app.Devices.VerifyAll();app.Watering.VerifyAll();
    }
    [Fact] public async Task MissingOwnershipCannotSendACommand() {
        using var app=new DeviceApiFactory();var user=Guid.NewGuid();var id=Guid.NewGuid();
        app.Devices.Setup(d=>d.GetAsync(user,id,It.IsAny<CancellationToken>())).ThrowsAsync(new DeviceException(DeviceError.NotFound,"No encontrado"));
        using var client=app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.NotFound,(await client.PostAsJsonAsync($"/api/devices/{id}/watering/start",new DeviceWateringCommand(Guid.NewGuid(),7,3,2000))).StatusCode);
        app.Devices.VerifyAll();
        app.Watering.VerifyNoOtherCalls();
    }
    [Fact] public async Task ConfigureRequiresAuthentication() {
        using var app=new DeviceApiFactory();using var client=app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,(await client.PutAsJsonAsync($"/api/devices/{Guid.NewGuid()}/watering",new DeviceWateringRequest(Guid.NewGuid(),7,3,false,true,0,30,75,2000,60000))).StatusCode);
        app.Watering.VerifyNoOtherCalls();
    }
    [Fact] public async Task ConfigurationIsSentOnlyAfterResolvingOwnership() {
        using var app=new DeviceApiFactory();var user=Guid.NewGuid();var id=Guid.NewGuid();
        DeviceDto device=new(id,"esp32-botania-01","Equipo",null,null,Guid.NewGuid(),null,null,"online",DateTimeOffset.UtcNow,-60,[]);
        var request=new DeviceWateringRequest(Guid.NewGuid(),7,3,true,true,0,30,75,2000,60000);
        app.Devices.Setup(d=>d.GetAsync(user,id,It.IsAny<CancellationToken>())).ReturnsAsync(device);
        app.Watering.Setup(w=>w.ConfigureAsync(device,request,It.IsAny<CancellationToken>())).ReturnsAsync(new DeviceSettingsResult("ack",7,4));
        using var client=app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.OK,(await client.PutAsJsonAsync($"/api/devices/{id}/watering",request)).StatusCode);
        app.Devices.VerifyAll();app.Watering.VerifyAll();
    }
}
