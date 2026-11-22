namespace BotanIA.Application.Devices;

public sealed class DeviceService(IDeviceStore store, IAppUserRepository users,
    IDeviceEventPublisher events, TimeProvider clock) : IDeviceService
{
    public async Task EnsureAccessAsync(Guid user, CancellationToken ct)
    {
        var account = await users.GetByIdAsync(user, ct);
        if (account is null || account.DisabledAt is not null)
            throw new DeviceException(DeviceError.Forbidden, "Dispositivos requiere una cuenta activa.");
    }

    public async Task<IReadOnlyList<DeviceDto>> ListAsync(Guid user, int offset, int limit, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        if (offset < 0 || limit is < 1 or > 100) throw Invalid("Paginacion invalida (limite 1 a 100).");
        return await store.ListAsync(user, offset, limit, ct);
    }

    public async Task<DeviceDto> GetAsync(Guid user, Guid id, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        return await store.GetAsync(user, id, ct) ?? throw new DeviceException(DeviceError.NotFound, "Dispositivo no encontrado.");
    }

    public async Task<DeviceDto> RegisterAsync(Guid user, RegisterDeviceRequest request, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        ValidatePlacement(request.Name, request.LocationId);
        var externalId = DeviceIdentity.Normalize(request.ExternalId);
        if (request.PlantId == Guid.Empty) throw Invalid("Planta invalida.");
        var now = clock.GetUtcNow();
        var device = await store.RegisterAsync(user, request with { ExternalId = externalId, Name = request.Name.Trim() }, now, ct);
        await events.PublishAsync(new(user, device.Id, "registered", now), ct);
        return device;
    }

    public async Task<DeviceLookupDto> LookupAsync(Guid user, DeviceLookupRequest request, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        return await store.LookupAsync(user, DeviceIdentity.Normalize(request.ExternalId), ct);
    }

    public async Task UpdateAsync(Guid user, Guid id, UpdateDeviceRequest request, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        ValidatePlacement(request.Name, request.LocationId);
        var now = clock.GetUtcNow();
        await store.UpdateAsync(user, id, request with { Name = request.Name.Trim() }, now, ct);
        await events.PublishAsync(new(user, id, "updated", now), ct);
    }

    public async Task AssignAsync(Guid user, Guid id, Guid? plantId, int channel, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        if (plantId == Guid.Empty) throw Invalid("Planta invalida.");
        var now = clock.GetUtcNow();
        if (channel is < 0 or > 3) throw Invalid("Elegí una posición de planta del 1 al 4.");
        await store.AssignAsync(user, id, plantId, channel, now, ct);
        await events.PublishAsync(new(user, id, "assignment", now), ct);
    }

    public async Task RetireAsync(Guid user, Guid id, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        var now = clock.GetUtcNow();
        await store.RetireAsync(user, id, now, ct);
        await events.PublishAsync(new(user, id, "retired", now), ct);
    }

    public async Task<ReadingPage> HistoryAsync(Guid user, Guid? deviceId, Guid? plantId, Guid? sensorId,
        DateTimeOffset from, DateTimeOffset to, long? beforeId, int limit, CancellationToken ct)
    {
        await EnsureAccessAsync(user, ct);
        if ((deviceId is null) == (plantId is null) || from >= to || to - from > TimeSpan.FromDays(31)
            || limit is < 1 or > 500 || beforeId is <= 0)
            throw Invalid("Consulta invalida: rango maximo de 31 dias, limite 1 a 500.");
        return await store.HistoryAsync(user, deviceId, plantId, sensorId, from.ToUniversalTime(), to.ToUniversalTime(), beforeId, limit, ct);
    }

    private static void ValidatePlacement(string name, Guid location)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100 || location == Guid.Empty)
            throw Invalid("Nombre o domicilio invalido.");
    }
    private static DeviceException Invalid(string message) => new(DeviceError.Invalid, message);
}

