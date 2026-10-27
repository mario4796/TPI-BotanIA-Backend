using System.Security.Claims;
using BotanIA.Application.Devices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace BotanIA.Api.Hubs;

[Authorize]
public sealed class DeviceHub(IDeviceService devices, IConfiguration configuration) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var origin = Context.GetHttpContext()?.Request.Headers.Origin.ToString();
        var allowed = configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
        if (!string.IsNullOrEmpty(origin) && !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase))
        { Context.Abort(); throw new HubException("Origen no permitido."); }
        if (!Guid.TryParse(Context.UserIdentifier, out var user))
        { Context.Abort(); throw new HubException("Sesion invalida."); }
        try { await devices.EnsureAccessAsync(user, Context.ConnectionAborted); }
        catch (DeviceException) { Context.Abort(); throw new HubException("Se requiere una cuenta activa."); }
        await base.OnConnectedAsync();
    }
    // Sin metodos para unirse a otros usuarios o dispositivos.
}

public sealed class DeviceUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var id = connection.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? connection.User.FindFirstValue("sub");
        return Guid.TryParse(id, out var user) ? user.ToString() : null;
    }
}

public sealed class DeviceEventPublisher(IHubContext<DeviceHub> hub, IServiceScopeFactory scopes,
    ILogger<DeviceEventPublisher> logger) : IDeviceEventPublisher
{
    public async Task PublishAsync(DeviceEvent change, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IDeviceService>().EnsureAccessAsync(change.OwnerUserId, cancellationToken);
            var device = await scope.ServiceProvider.GetRequiredService<IDeviceStore>().GetAsync(change.OwnerUserId, change.DeviceId, cancellationToken);
            await hub.Clients.User(change.OwnerUserId.ToString()).SendAsync("deviceUpdated",
                new { change.DeviceId, change.Kind, change.At, Device = device }, cancellationToken);
        }
        catch (DeviceException ex) when (ex.Error == DeviceError.Forbidden) { }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // La transaccion ya esta confirmada: SignalR avisa y REST es la fuente de verdad.
            logger.LogWarning(ex, "No se pudo emitir deviceUpdated para {DeviceId}.", change.DeviceId);
        }
    }
}
