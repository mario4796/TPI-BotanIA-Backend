using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Devices;

public sealed class DeviceStore(BotanIADbContext db, IOptions<MqttOptions> options, DeviceLiveTelemetry live) : IDeviceStore
{
    public async Task<DeviceLookupDto> LookupAsync(Guid owner, string externalId, CancellationToken ct)
    {
        var alreadyRegistered = await db.Devices.AnyAsync(
            d => d.ExternalId == externalId && (d.RetiredAt == null || d.OwnerUserId != owner), ct);
        return new(externalId, DeviceIdentity.Model, alreadyRegistered);
    }
    public async Task<IReadOnlyList<DeviceDto>> ListAsync(Guid owner, int offset, int limit, CancellationToken ct)
    {
        var devices = await db.Devices.AsNoTracking().Where(d => d.OwnerUserId == owner && d.RetiredAt == null)
            .OrderBy(d => d.CreatedAt).ThenBy(d => d.Id).Skip(offset).Take(limit).ToListAsync(ct);
        return await Describe(devices, ct);
    }

    public async Task<DeviceDto?> GetAsync(Guid owner, Guid id, CancellationToken ct)
    {
        var device = await db.Devices.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id && d.OwnerUserId == owner && d.RetiredAt == null, ct);
        return device is null ? null : (await Describe([device], ct))[0];
    }

    private async Task<IReadOnlyList<DeviceDto>> Describe(List<Device> devices, CancellationToken ct)
    {
        var ids = devices.Select(d => d.Id).ToArray();
        if (ids.Length == 0) return [];
        var sensors = await db.DeviceSensors.AsNoTracking().Where(s => ids.Contains(s.DeviceId)).OrderBy(s => s.SensorKey).ToListAsync(ct);
        var sensorIds = sensors.Select(s => s.Id).ToArray();
        var readings = await db.SensorReadings.AsNoTracking().Where(r => sensorIds.Contains(r.DeviceSensorId))
            .GroupBy(r => r.DeviceSensorId).Select(g => g.OrderByDescending(r => r.ObservedAt).ThenByDescending(r => r.Id).First()).ToListAsync(ct);
        var messages = await db.DeviceTelemetryMessages.AsNoTracking().Where(m => ids.Contains(m.DeviceId))
            .GroupBy(m => m.DeviceId).Select(g => g.OrderByDescending(m => m.ObservedAt).ThenByDescending(m => m.Id).First()).ToListAsync(ct);
        var assignments = await db.DevicePlantAssignments.AsNoTracking().Where(a => ids.Contains(a.DeviceId) && a.UnassignedAt == null).ToListAsync(ct);
        var plantIds = assignments.Select(a => a.PlantId).ToArray();
        var plantNames = await db.Plants.AsNoTracking().Where(p => plantIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, p => p.Name, ct);
        return devices.Select(d =>
        {
            var message = messages.FirstOrDefault(m => m.DeviceId == d.Id);
            var snapshot = new DeviceDto(d.Id, d.ExternalId, d.Name, d.Model, d.FirmwareVersion, d.LocationId, d.LocationAreaId,
                assignments.FirstOrDefault(a => a.DeviceId == d.Id && a.Channel == 0)?.PlantId, d.Status, d.LastSeenAt, message?.Rssi,
                sensors.Where(s => s.DeviceId == d.Id).Select(s =>
                {
                    var r = readings.FirstOrDefault(r => r.DeviceSensorId == s.Id);
                    return new SensorValueDto(s.Id, s.SensorKey, s.MeasurementType, s.Unit, s.Enabled,
                        r?.Value, r?.ObservedAt, r?.Quality, s.Enabled && d.LastTelemetryObservedAt == message?.ObservedAt && d.LastTelemetryObservedAt is not null && r is not null && r.TelemetryMessageId == message?.Id && r.Quality == "valid");
                }).ToList(), Assignments: assignments.Where(a => a.DeviceId == d.Id).OrderBy(a => a.Channel)
                    .Select(a => new DevicePlantAssignmentDto(a.Channel, a.PlantId, plantNames[a.PlantId])).ToArray());
            var current = live.Apply(snapshot, d);
            return current with { NamesSync = DevicePlantNames.Describe(current) };
        }).ToList();
    }

    public async Task<DeviceDto> RegisterAsync(Guid owner, RegisterDeviceRequest request, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({request.ExternalId}, 0))", ct);
        var device = await db.Devices.FromSqlInterpolated($"SELECT * FROM iot.device WHERE external_id = {request.ExternalId} FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (device is not null && (device.RetiredAt is null || device.OwnerUserId != owner))
            throw Conflict("Este dispositivo ya está registrado. Si es tuyo, cambiá la planta desde su configuración o dalo de baja antes de volver a registrarlo.");
        await ValidatePlacement(owner, request.LocationId, request.LocationAreaId, ct);
        if (request.PlantId is not null && !await db.Plants.AnyAsync(p => p.Id == request.PlantId && p.OwnerUserId == owner
            && p.ArchivedAt == null && p.LocationId == request.LocationId
            && (request.LocationAreaId == null || p.LocationAreaId == request.LocationAreaId), ct))
            throw Invalid("La planta debe pertenecer a tu cuenta y compartir domicilio y sector con el dispositivo.");
        if (request.PlantId is not null)
            await EnsurePlantAvailable(request.PlantId.Value, device?.Id, ct);
        if (device is null)
        {
            device = new Device { OwnerUserId = owner, ExternalId = request.ExternalId, Name = request.Name,
                LocationId = request.LocationId, LocationAreaId = request.LocationAreaId, Model = DeviceIdentity.Model,
                CreatedAt = now, UpdatedAt = now };
            db.Devices.Add(device);
            foreach (var (key, type, unit) in new[] {
                ("temperature", "temperature", "°C"), ("air_humidity", "air_humidity", "%"),
                ("soil_moisture", "soil_moisture", "%"), ("light", "relative_light", "%"),
                ("soil_moisture_1", "soil_moisture", "%"), ("soil_moisture_2", "soil_moisture", "%"),
                ("soil_moisture_3", "soil_moisture", "%"), ("soil_moisture_4", "soil_moisture", "%") })
                db.DeviceSensors.Add(new DeviceSensor { DeviceId = device.Id, SensorKey = key,
                    MeasurementType = type, Unit = unit, CreatedAt = now, CalibrationVersion = "uncalibrated" });
        }
        else
        {
            // Conservar identidad, sensores e historial; esperar telemetria nueva tras reactivar.
            device.RetiredAt = null;
            device.ReportedConfiguration = null;
            device.ConfigurationReceivedAt = null;
            device.Status = "provisioning";
            device.Name = request.Name;
            device.LocationId = request.LocationId;
            device.LocationAreaId = request.LocationAreaId;
            device.LastSeenAt = null;
            device.CurrentBootId = null;
            device.LastTelemetryObservedAt = null;
            device.UpdatedAt = now;
        }
        if (request.PlantId is not null) db.DevicePlantAssignments.Add(new DevicePlantAssignment {
            DeviceId = device.Id, PlantId = request.PlantId.Value, AssignedAt = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (await GetAsync(owner, device.Id, ct))!;
    }

    private async Task<Device> LockDevice(Guid owner, Guid id, CancellationToken ct)
    {
        return await db.Devices.FromSqlInterpolated($"SELECT * FROM iot.device WHERE id = {id} AND owner_user_id = {owner} AND retired_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct) ?? throw Missing();
    }

    private async Task ValidatePlacement(Guid owner, Guid location, Guid? area, CancellationToken ct)
    {
        if (!await db.Locations.AnyAsync(l => l.Id == location && l.OwnerUserId == owner && l.ArchivedAt == null, ct))
            throw Invalid("Domicilio no disponible para este usuario.");
        if (area is not null && !await db.LocationAreas.AnyAsync(a => a.Id == area && a.LocationId == location && a.ArchivedAt == null, ct))
            throw Invalid("El sector no pertenece al domicilio o esta archivado.");
    }

    public async Task UpdateAsync(Guid owner, Guid id, UpdateDeviceRequest request, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await LockDevice(owner, id, ct);
        await ValidatePlacement(owner, request.LocationId, request.LocationAreaId, ct);
        var incompatible = await (from a in db.DevicePlantAssignments join p in db.Plants on a.PlantId equals p.Id
            where a.DeviceId == id && a.UnassignedAt == null
                && (p.LocationId != request.LocationId || (request.LocationAreaId != null && p.LocationAreaId != request.LocationAreaId)) select a).AnyAsync(ct);
        if (incompatible) throw Conflict("Desvinculá las plantas antes de trasladar el dispositivo a otra ubicación.");
        device.Name = request.Name; device.LocationId = request.LocationId;
        device.LocationAreaId = request.LocationAreaId; device.UpdatedAt = now;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task AssignAsync(Guid owner, Guid id, Guid? plantId, int channel, DateTimeOffset now, CancellationToken ct)
    {
        if (channel is < 0 or > 3) throw Invalid("Elegí una posición de planta del 1 al 4.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await LockDevice(owner, id, ct);
        if (plantId is not null)
        {
            var plant = await db.Plants.SingleOrDefaultAsync(p => p.Id == plantId && p.OwnerUserId == owner && p.ArchivedAt == null, ct)
                ?? throw Missing();
            if (plant.LocationId != device.LocationId || (device.LocationAreaId != null && plant.LocationAreaId != device.LocationAreaId))
                throw Invalid("Elegí una planta del domicilio y, si está indicado, del sector del dispositivo.");
            await EnsurePlantAvailable(plantId.Value, id, ct);
            if (await db.DevicePlantAssignments.AnyAsync(a => a.DeviceId == id && a.PlantId == plantId
                && a.Channel != channel && a.UnassignedAt == null, ct))
                throw Conflict("Esta planta ya está asignada a otra posición. Desvinculala antes de moverla.");
        }
        var active = await db.DevicePlantAssignments.SingleOrDefaultAsync(a => a.DeviceId == id && a.Channel == channel && a.UnassignedAt == null, ct);
        if (active?.PlantId == plantId) return;
        if (active is not null) { active.UnassignedAt = now; await db.SaveChangesAsync(ct); }
        if (plantId is not null) db.DevicePlantAssignments.Add(new DevicePlantAssignment { DeviceId = id, PlantId = plantId.Value, Channel = channel, AssignedAt = now });
        device.UpdatedAt = now;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task RetireAsync(Guid owner, Guid id, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await LockDevice(owner, id, ct);
        device.RetiredAt = now; device.UpdatedAt = now; device.Status = "retired";
        var active = await db.DevicePlantAssignments.Where(a => a.DeviceId == id && a.UnassignedAt == null).ToListAsync(ct);
        foreach (var assignment in active) assignment.UnassignedAt = now;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    private async Task EnsurePlantAvailable(Guid plantId, Guid? currentDeviceId, CancellationToken ct)
    {
        // Serialize registration and reassignment attempts for the same plant.
        var key = $"plant-device-assignment:{plantId}";
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", ct);
        if (await (from assignment in db.DevicePlantAssignments
                   join device in db.Devices on assignment.DeviceId equals device.Id
                   where assignment.PlantId == plantId && assignment.UnassignedAt == null
                       && device.RetiredAt == null && assignment.DeviceId != currentDeviceId
                   select assignment).AnyAsync(ct))
            throw Conflict("Esta planta ya tiene un dispositivo asociado. Desvinculalo o dalo de baja antes de asociar otro.");
    }

    public async Task<ReadingPage> HistoryAsync(Guid owner, Guid? deviceId, Guid? plantId, Guid? sensorId,
        DateTimeOffset start, DateTimeOffset end, long? beforeId, int limit, CancellationToken ct)
    {
        if (deviceId is not null && !await db.Devices.AnyAsync(d => d.Id == deviceId && d.OwnerUserId == owner, ct)) throw Missing();
        if (plantId is not null && !await db.Plants.AnyAsync(p => p.Id == plantId && p.OwnerUserId == owner, ct)) throw Missing();
        var query = from r in db.SensorReadings.AsNoTracking()
            join s in db.DeviceSensors on r.DeviceSensorId equals s.Id
            join d in db.Devices on s.DeviceId equals d.Id
            where d.OwnerUserId == owner && r.ObservedAt >= start && r.ObservedAt < end
                && (deviceId == null || d.Id == deviceId) && (sensorId == null || s.Id == sensorId)
                && (beforeId == null || r.Id < beforeId)
            select new { r, s, d };
        if (plantId is not null)
            query = query.Where(x => db.DevicePlantAssignments.Any(a => a.DeviceId == x.d.Id && a.PlantId == plantId
                && a.AssignedAt <= x.r.ObservedAt && (a.UnassignedAt == null || x.r.ObservedAt < a.UnassignedAt)
                && (x.s.MeasurementType != "soil_moisture" || x.s.SensorKey == "soil_moisture_" + (a.Channel + 1))));
        var rows = await query.OrderByDescending(x => x.r.Id).Take(limit + 1)
            .Select(x => new ReadingDto(x.r.Id, x.s.Id, x.s.SensorKey, x.s.Unit, x.r.ObservedAt, x.r.ReceivedAt, x.r.Value, x.r.Quality)).ToListAsync(ct);
        var more = rows.Count > limit;
        if (more) rows.RemoveAt(limit);
        return new(rows, more ? rows[^1].Id : null);
    }

    public async Task<DeviceEvent?> IngestAsync(string externalId, ValidatedTelemetry telemetry, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await db.Devices.FromSqlInterpolated($"SELECT * FROM iot.device WHERE external_id = {externalId} AND retired_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        if (device is null) return null;
        var e = telemetry.Envelope;
        if (!live.Accepts(device.Id, telemetry)) return null;
        if (device.LastTelemetryObservedAt > e.ObservedAt) return null;
        if (!DeviceConfigurationStore.Stage(device, telemetry.Report.Configuration, now, true)) return null;
        if (await db.DeviceTelemetryMessages.AnyAsync(m => m.DeviceId == device.Id && m.BootId == e.BootId && m.Sequence == e.Sequence, ct)) return null;
        var lastStoredAt = await db.DeviceTelemetryMessages.Where(m => m.DeviceId == device.Id)
            .OrderByDescending(m => m.ReceivedAt).Select(m => (DateTimeOffset?)m.ReceivedAt).FirstOrDefaultAsync(ct);
        // Se decide bajo el mismo bloqueo de fila. Sobrevive a reinicios de la API.
        var storeHistory = device.LastTelemetryObservedAt is null
            || DeviceLiveTelemetry.ShouldPersist(lastStoredAt, now, options.Value.HistoryIntervalSeconds);
        if (storeHistory)
        {
            var message = new DeviceTelemetryMessage { DeviceId = device.Id, BootId = e.BootId, Sequence = e.Sequence,
                ObservedAt = e.ObservedAt, ReceivedAt = now, Rssi = e.Rssi };
            db.DeviceTelemetryMessages.Add(message);
            await db.SaveChangesAsync(ct); // Obtener identity antes de insertar las lecturas.
            var sensors = await db.DeviceSensors.Where(s => s.DeviceId == device.Id && s.Enabled).ToListAsync(ct);
            foreach (var sample in telemetry.Samples)
            {
                var sensor = sensors.SingleOrDefault(s => s.SensorKey == sample.Key);
                if (sensor is null) continue;
                db.SensorReadings.Add(new SensorReading { DeviceSensorId = sensor.Id, TelemetryMessageId = message.Id,
                    ObservedAt = e.ObservedAt, ReceivedAt = now, Value = sample.Value, Quality = sample.Quality,
                    RawPayload = telemetry.RawPayload });
            }
        }
        // La conectividad sigue cada mensaje, aunque no toque guardar historial.
        if (device.LastTelemetryObservedAt == null || e.ObservedAt > device.LastTelemetryObservedAt)
        {
            device.LastTelemetryObservedAt = e.ObservedAt;
            device.FirmwareVersion = e.FirmwareVersion;
            if (e.ObservedAt >= now.AddSeconds(-options.Value.OfflineAfterSeconds))
            {
                device.CurrentBootId = e.BootId; device.LastSeenAt = now; device.Status = "online";
            }
            device.UpdatedAt = now;
        }
        if (storeHistory)
            await PlantTelemetryTimeline.StageAsync(db, device.Id, e.ObservedAt, telemetry.Samples, ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        live.Update(device.Id, telemetry, now);
        return new(device.OwnerUserId, device.Id, "telemetry", now);
    }

    public async Task<DeviceEvent?> StatusAsync(string externalId, DeviceStatusEnvelope status, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var device = await db.Devices.FromSqlInterpolated($"SELECT * FROM iot.device WHERE external_id = {externalId} AND retired_at IS NULL FOR UPDATE")
            .SingleOrDefaultAsync(ct);
        // Solo telemetria fresca acredita online. Un LWT viejo no desconecta otra sesion.
        if (device is null || device.CurrentBootId != status.BootId || status.Status != "offline" || device.Status == "offline") return null;
        device.Status = "offline"; device.UpdatedAt = now;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return new(device.OwnerUserId, device.Id, "status", now);
    }

    public async Task<IReadOnlyList<DeviceEvent>> MarkOfflineAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken ct)
    {
        // Bloqueo compartido con ingestion: revalidar el cutoff despues de adquirirlo.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var devices = await db.Devices.FromSqlInterpolated($"SELECT * FROM iot.device WHERE status = 'online' AND retired_at IS NULL AND last_seen_at < {cutoff} FOR UPDATE")
            .ToListAsync(ct);
        foreach (var device in devices) { device.Status = "offline"; device.UpdatedAt = now; }
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return devices.Select(d => new DeviceEvent(d.OwnerUserId, d.Id, "status", now)).ToList();
    }

    private static DeviceException Missing() => new(DeviceError.NotFound, "Dispositivo o planta no encontrado.");
    private static DeviceException Invalid(string message) => new(DeviceError.Invalid, message);
    private static DeviceException Conflict(string message) => new(DeviceError.Conflict, message);
}
