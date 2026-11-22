using System.Collections.Concurrent;
using BotanIA.Application.Devices;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Devices;

public sealed class DeviceNameSyncWorker(IServiceScopeFactory scopes, IOptions<MqttOptions> options,
    TimeProvider clock, ILogger<DeviceNameSyncWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        var retryAt = new ConcurrentDictionary<Guid, DateTimeOffset>();
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<BotanIADbContext>();
                var cutoff = clock.GetUtcNow().AddSeconds(-15);
                var devices = await (from device in db.Devices.AsNoTracking()
                    join user in db.Users on device.OwnerUserId equals user.Id
                    where device.RetiredAt == null && user.DisabledAt == null && device.Status == "online"
                        && device.ReportedConfiguration != null && device.LastSeenAt >= cutoff
                    select new { device.Id, device.OwnerUserId }).ToListAsync(stoppingToken);
                var eligible = devices.Select(d => d.Id).ToHashSet();
                foreach (var id in retryAt.Keys) if (!eligible.Contains(id)) retryAt.TryRemove(id, out _);
                await Parallel.ForEachAsync(devices, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = stoppingToken },
                    async (device, ct) =>
                    {
                        if (retryAt.TryGetValue(device.Id, out var next) && clock.GetUtcNow() < next) return;
                        try
                        {
                            using var work = scopes.CreateScope();
                            if (await work.ServiceProvider.GetRequiredService<DeviceNameSynchronizer>()
                                .SynchronizeAsync(device.OwnerUserId, device.Id, ct))
                                retryAt[device.Id] = clock.GetUtcNow().AddSeconds(15);
                        }
                        catch (DeviceException ex)
                        {
                            retryAt[device.Id] = clock.GetUtcNow().AddSeconds(15);
                            logger.LogDebug("Nombres del LCD pendientes para {DeviceId}: {Reason}", device.Id, ex.Message);
                        }
                    });
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "No se pudieron sincronizar los nombres del LCD; se reintentará."); }
            try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
