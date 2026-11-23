namespace BotanIA.Application.Devices;

public sealed class DeviceNameSynchronizer(IDeviceStore store, IDeviceNames remote,
    IAppUserRepository users, TimeProvider clock)
{
    public async Task<bool> SynchronizeAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var user = await users.GetByIdAsync(owner, ct);
        if (user is null || user.DisabledAt is not null) return false;
        var device = await store.GetAsync(owner, id, ct);
        if (device?.Status != "online" || device.State is not { } state
            || state.Service || state.PersistenceFault || state.TelemetryAt is not { } at
            || at < clock.GetUtcNow().AddSeconds(-15) || at > clock.GetUtcNow().AddSeconds(5)) return false;
        var desired = DevicePlantNames.Describe(device);
        if (!desired.Pending) return false;
        await remote.SetNamesAsync(device.ExternalId, state, desired.LcdNames.ToArray(), desired.Enabled.ToArray(), ct);
        // Only config/state or telemetry can confirm the actual configuration.
        // The desired names are derived again on every pass, surviving API resets,
        // offline assignments, plant renames and assignments changed in flight.
        return true;
    }
}
