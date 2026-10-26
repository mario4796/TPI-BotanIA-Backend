using BotanIA.Application.Plants;
using BotanIA.Application.Climate;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantRepository : IPlantRepository
{
    private readonly BotanIADbContext _db;

    public PlantRepository(BotanIADbContext db) => _db = db;

    public Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Plants.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PlantSummaryDto>> GetSummariesByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants
            where plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            orderby plant.CreatedAt descending
            select new PlantSummaryDto(
                plant.Id,
                plant.Name,
                s != null ? s.CommonName : null,
                s != null ? s.ScientificName : null,
                s != null ? s.Category : null,
                l != null ? l.Name : null,
                plant.LifecycleStage,
                plant.Environment,
                plant.PotType,
                plant.PotVolumeLiters,
                _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.StorageKey)
                    .FirstOrDefault(),
                plant.AcquiredAt,
                plant.CreatedAt
            )
        ).ToListAsync(cancellationToken);
    }

    public async Task<PlantDetailDto?> GetDetailByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plantData = await (
            from plant in _db.Plants
            where plant.Id == plantId && plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            select new
            {
                Plant = plant,
                Species = s,
                Location = l
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (plantData is null)
        {
            return null;
        }

        var photos = await _db.PlantPhotos
            .Where(photo => photo.PlantId == plantId && photo.ArchivedAt == null)
            .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
            .Select(photo => new PlantPhotoDto(
                photo.Id,
                photo.StorageKey,
                photo.Kind,
                photo.AltText,
                photo.CapturedAt ?? photo.CreatedAt,
                photo.HealthStatus ?? (photo.Kind == "profile" ? "healthy" : null),
                photo.HealthSummary
            ))
            .ToListAsync(cancellationToken);

        return new PlantDetailDto(
            plantData.Plant.Id,
            plantData.Plant.OwnerUserId,
            plantData.Plant.Name,
            plantData.Plant.LifecycleStage,
            plantData.Plant.Environment,
            plantData.Plant.PotType,
            plantData.Plant.PotVolumeLiters,
            plantData.Plant.AcquiredAt,
            plantData.Plant.Notes,
            plantData.Plant.CreatedAt,
            plantData.Plant.UpdatedAt,
            plantData.Species != null ? plantData.Species.Id : null,
            plantData.Species != null ? plantData.Species.CommonName : null,
            plantData.Species != null ? plantData.Species.ScientificName : null,
            plantData.Species != null ? plantData.Species.Category : null,
            plantData.Species != null ? plantData.Species.Description : null,
            plantData.Location != null ? plantData.Location.Id : null,
            plantData.Location != null ? plantData.Location.Name : null,
            plantData.Location != null ? plantData.Location.City : null,
            photos
        );
    }

    public Task<string?> GetLifecycleStageAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _db.Plants
            .Where(p => p.Id == plantId && p.OwnerUserId == userId && p.ArchivedAt == null)
            .Select(p => p.LifecycleStage)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default,
        Guid? locationId = null)
    {
        var plants = await (
            from plant in _db.Plants
            where plant.OwnerUserId == userId
                  && plant.ArchivedAt == null
                  && (!locationId.HasValue || plant.LocationId == locationId.Value)
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            orderby plant.CreatedAt descending
            select new
            {
                Plant = plant,
                Species = s,
                Location = l,
                Photo = _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .FirstOrDefault(),
                Health = _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.HealthStatus ?? (photo.Kind == "profile" ? "healthy" : null))
                    .FirstOrDefault(),
                NextWateringDate = _db.PlantTasks
                    .Where(t => t.PlantId == plant.Id && t.Status == "pending" && t.ActionType == "water")
                    .OrderBy(t => t.DueAt)
                    .Select(t => t.DueAt)
                    .FirstOrDefault(),
                MoistureReading = (
                    from a in _db.DevicePlantAssignments
                    where a.PlantId == plant.Id && a.UnassignedAt == null
                    join sensor in _db.DeviceSensors on a.DeviceId equals sensor.DeviceId
                    where sensor.MeasurementType == "soil_moisture"
                    join reading in _db.SensorReadings on sensor.Id equals reading.DeviceSensorId
                    orderby reading.ObservedAt descending
                    select (decimal?)reading.Value
                ).FirstOrDefault()
            }
        ).ToListAsync(cancellationToken);

        return plants.Select(item => new PlantCatalogItemDto(
            Id: item.Plant.Id,
            Name: item.Plant.Name,
            ScientificName: item.Species?.ScientificName ?? item.Species?.CommonName ?? item.Plant.Name,
            Location: item.Location?.Name ?? "General",
            Status: MapHealthStatus(item.Health),
            Moisture: item.MoistureReading,
            NextWatering: item.NextWateringDate.HasValue 
                ? item.NextWateringDate.Value.ToString("dd/MM/yyyy") 
                : "En 2 días",
            Category: MapCategory(item.Species?.Category),
            Image: item.Photo?.StorageKey ?? "demo/plants/default.jpg",
            Alt: item.Photo?.AltText ?? item.Plant.Name
        )).ToList();
    }

    public async Task<PlantCatalogItemDto?> GetCatalogItemByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var item = await (
            from plant in _db.Plants
            where plant.Id == plantId && plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            select new
            {
                Plant = plant,
                Species = s,
                Location = l,
                Photo = _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .FirstOrDefault(),
                Health = _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.HealthStatus ?? (photo.Kind == "profile" ? "healthy" : null))
                    .FirstOrDefault(),
                NextWateringDate = _db.PlantTasks
                    .Where(t => t.PlantId == plant.Id && t.Status == "pending" && t.ActionType == "water")
                    .OrderBy(t => t.DueAt)
                    .Select(t => t.DueAt)
                    .FirstOrDefault(),
                MoistureReading = (
                    from a in _db.DevicePlantAssignments
                    where a.PlantId == plant.Id && a.UnassignedAt == null
                    join sensor in _db.DeviceSensors on a.DeviceId equals sensor.DeviceId
                    where sensor.MeasurementType == "soil_moisture"
                    join reading in _db.SensorReadings on sensor.Id equals reading.DeviceSensorId
                    orderby reading.ObservedAt descending
                    select (decimal?)reading.Value
                ).FirstOrDefault()
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (item is null) return null;

        return new PlantCatalogItemDto(
            Id: item.Plant.Id,
            Name: item.Plant.Name,
            ScientificName: item.Species?.ScientificName ?? item.Species?.CommonName ?? item.Plant.Name,
            Location: item.Location?.Name ?? "General",
            Status: MapHealthStatus(item.Health),
            Moisture: item.MoistureReading,
            NextWatering: item.NextWateringDate.HasValue
                ? item.NextWateringDate.Value.ToString("dd/MM/yyyy")
                : "En 2 días",
            Category: MapCategory(item.Species?.Category),
            Image: item.Photo?.StorageKey ?? "demo/plants/default.jpg",
            Alt: item.Photo?.AltText ?? item.Plant.Name
        );
    }

    public async Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(
     Guid plantId,
     Guid userId,
     CancellationToken cancellationToken = default)
    {
        var inicioHoyUtc = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);

        var plantData = await (
            from plant in _db.Plants
            where plant.Id == plantId && plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            select new
            {
                Plant = plant,
                Species = s,
                Location = l,
                Photo = _db.PlantPhotos
                    .Where(p => p.PlantId == plant.Id && p.ArchivedAt == null)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .FirstOrDefault(),
                RegadaHoy = _db.CareEvents
                    .Any(c => c.PlantId == plant.Id && c.CareType == "watering" && c.OccurredAt >= inicioHoyUtc)
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (plantData is null) return null;

        // LÓGICA DEL CALENDARIO
        var hoyUtc = DateTimeOffset.UtcNow;
        var startDate = hoyUtc.AddDays(-1);
        var endDate = hoyUtc.AddDays(7);

        var tareasRaw = await _db.PlantTasks
            .Where(t => t.PlantId == plantId && t.DueAt >= startDate && t.DueAt <= endDate)
            .OrderBy(t => t.DueAt)
            .Select(t => new { t.Id, t.DueAt, t.Title, t.Status })
            .ToListAsync(cancellationToken);

        var culture = new System.Globalization.CultureInfo("es-AR");

        var calendario = tareasRaw
            .Select(t => new CalendarioItemDto(
                Id: t.Id,
                Dia: t.DueAt.HasValue ? t.DueAt.Value.ToString("dddd dd", culture) : "Pendiente",
                Tarea: t.Title,
                ColorTexto: t.Status == "completed" ? "text-healthy" : "text-muted",
                EsHoy: t.DueAt.HasValue && t.DueAt.Value.Date == hoyUtc.Date
            ))
            .ToList();

        const int CantidadMock = 1;

        return new SeedSheetDataDto(
            Id: plantData.Plant.Id,
            Nombre: plantData.Plant.Name,
            NombreCientifico: string.IsNullOrWhiteSpace(plantData.Species?.ScientificName) ? "Sin identificar" : plantData.Species!.ScientificName!,
            ImageUrl: plantData.Photo?.StorageKey ?? "/plants/seedling.png",
            FechaSiembra: plantData.Plant.AcquiredAt?.ToString("yyyy-MM-dd") ?? plantData.Plant.CreatedAt.ToString("yyyy-MM-dd"),
            Ubicacion: plantData.Location?.Name ?? "General",
            DiasEstimadosGerminacion: 14,
            RegadaHoy: plantData.RegadaHoy,
            Notas: plantData.Plant.Notes ?? "",
            Cantidad: CantidadMock,
            Environment: plantData.Plant.Environment,
            PotType: plantData.Plant.PotType,
            Calendario: calendario // Agregado el calendario
        );
    }

    public async Task<SeedlingSheetDataDto?> GetSeedlingSheetByIdAsync(
     Guid plantId,
     Guid userId,
     CancellationToken cancellationToken = default)
    {
        var plantData = await (
            from plant in _db.Plants
            where plant.Id == plantId && plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            select new
            {
                Plant = plant,
                Species = s,
                Location = l,
                Photo = _db.PlantPhotos
                    .Where(p => p.PlantId == plant.Id && p.ArchivedAt == null)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .FirstOrDefault(),
                MoistureReading = (
                    from a in _db.DevicePlantAssignments
                    where a.PlantId == plant.Id && a.UnassignedAt == null
                    join sensor in _db.DeviceSensors on a.DeviceId equals sensor.DeviceId
                    where sensor.MeasurementType == "soil_moisture"
                    join reading in _db.SensorReadings on sensor.Id equals reading.DeviceSensorId
                    orderby reading.ObservedAt descending
                    select (decimal?)reading.Value
                ).FirstOrDefault()
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (plantData is null) return null;

        // LÓGICA DEL CALENDARIO
        var hoyUtc = DateTimeOffset.UtcNow;
        var startDate = hoyUtc.AddDays(-1);
        var endDate = hoyUtc.AddDays(7);

        var tareasRaw = await _db.PlantTasks
            .Where(t => t.PlantId == plantId && t.DueAt >= startDate && t.DueAt <= endDate)
            .OrderBy(t => t.DueAt)
            .Select(t => new { t.Id, t.DueAt, t.Title, t.Status })
            .ToListAsync(cancellationToken);

        var culture = new System.Globalization.CultureInfo("es-AR");

        var calendario = tareasRaw
            .Select(t => new CalendarioItemDto(
                Id: t.Id,
                Dia: t.DueAt.HasValue ? t.DueAt.Value.ToString("dddd dd", culture) : "Pendiente",
                Tarea: t.Title,
                ColorTexto: t.Status == "completed" ? "text-healthy" : "text-muted",
                EsHoy: t.DueAt.HasValue && t.DueAt.Value.Date == hoyUtc.Date
            ))
            .ToList();

        string acclimationStage = plantData.Plant.LifecycleStage == "juvenile" ? "true_leaves" : "cotyledons";

        return new SeedlingSheetDataDto(
            Id: plantData.Plant.Id,
            Name: plantData.Plant.Name,
            ScientificName: string.IsNullOrWhiteSpace(plantData.Species?.ScientificName) ? "Sin identificar" : plantData.Species!.ScientificName,
            Location: plantData.Location?.Name ?? "General",
            SproutDate: plantData.Plant.AcquiredAt ?? DateOnly.FromDateTime(plantData.Plant.CreatedAt.UtcDateTime),
            ImageUrl: plantData.Photo?.StorageKey,
            Moisture: plantData.MoistureReading.HasValue ? (int?)Convert.ToInt32(Math.Round(plantData.MoistureReading.Value)) : null,
            AcclimationStage: acclimationStage,
            Calendario: calendario // Agregado el calendario
        );
    }

    public async Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(
    Guid plantId,
    Guid userId,
    CancellationToken cancellationToken = default)
    {
        var plantData = await (
            from plant in _db.Plants
            where plant.Id == plantId && plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            select new
            {
                Plant = plant,
                Species = s,
                Location = l,
                Photo = _db.PlantPhotos
                    .Where(p => p.PlantId == plant.Id && p.ArchivedAt == null)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .FirstOrDefault(),
                Health = _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.HealthStatus ?? (photo.Kind == "profile" ? "healthy" : null))
                    .FirstOrDefault(),
                DeviceId = (
                    from a in _db.DevicePlantAssignments
                    where a.PlantId == plant.Id && a.UnassignedAt == null
                    join d in _db.Devices on a.DeviceId equals d.Id
                    select d.ExternalId
                ).FirstOrDefault(),
                MoistureReading = (
                    from a in _db.DevicePlantAssignments
                    where a.PlantId == plant.Id && a.UnassignedAt == null
                    join sensor in _db.DeviceSensors on a.DeviceId equals sensor.DeviceId
                    where sensor.MeasurementType == "soil_moisture"
                    join reading in _db.SensorReadings on sensor.Id equals reading.DeviceSensorId
                    orderby reading.ObservedAt descending
                    select (decimal?)reading.Value
                ).FirstOrDefault(),
                ProximaFertilizacion = _db.PlantTasks
                    .Where(t => t.PlantId == plant.Id && t.Status == "pending" && t.ActionType == "fertilize")
                    .OrderBy(t => t.DueAt)
                    .Select(t => t.DueAt)
                    .FirstOrDefault()
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (plantData is null) return null;

        var recomendaciones = await _db.Recommendations
            .Where(r => r.PlantId == plantId && r.Status == "active")
            .OrderByDescending(r => r.CreatedAt)
            .Take(3)
            .Select(r => new RecomendacionItemDto(r.Reason ?? r.ActionType, r.Instructions ?? ""))
            .ToListAsync(cancellationToken);

        // 1. Mantenemos las fechas como DateTimeOffset (UTC puro, Offset 0) para que Postgres no se queje
        var hoyUtc = DateTimeOffset.UtcNow;
        var startDate = hoyUtc.AddDays(-1);
        var endDate = hoyUtc.AddDays(7);

        var tareasRaw = await _db.PlantTasks
            .Where(t => t.PlantId == plantId && t.DueAt >= startDate && t.DueAt <= endDate)
            .OrderBy(t => t.DueAt)
            .Select(t => new
            {
                t.Id,
                t.DueAt,
                t.Title,
                t.Status
            })
            .ToListAsync(cancellationToken);

        var culture = new System.Globalization.CultureInfo("es-AR");

        // 2. Usamos "hoyUtc.Date" acá en memoria (C#), donde ya no afecta a la base de datos
        var calendario = tareasRaw
            .Select(t => new CalendarioItemDto(
                Id: t.Id,
                Dia: t.DueAt.HasValue ? t.DueAt.Value.ToString("dddd dd", culture) : "Pendiente",
                Tarea: t.Title,
                ColorTexto: t.Status == "completed" ? "text-healthy" : "text-muted",
                EsHoy: t.DueAt.HasValue && t.DueAt.Value.Date == hoyUtc.Date // Comparación segura en memoria
            ))
            .ToList();

        var sensorInfo = new SensorInfoDto(
            Conectado: !string.IsNullOrEmpty(plantData.DeviceId),
            IdUnidad: plantData.DeviceId
        );

        var luzInfo = new LuzInfoDto(
            Tipo: "Luz natural indirecta",
            Detalle: "6-8 horas diarias recomendadas",
            Porcentaje: 75
        );

        var humedadInfo = new HumedadInfoDto(
            Actual: plantData.MoistureReading,
            RangoOptimo: "40% - 60%"
        );

        var estado = MapHealthStatus(plantData.Health);

        // 2. Arreglado el error de sintaxis en el string
        var etiquetas = $"{(plantData.Species?.Category ?? "Planta")} · {(plantData.Plant.Environment ?? "Interior")}";

        var descripcion = plantData.Species?.Description ?? plantData.Plant.Notes ?? "Sin descripción.";
        var proximaFert = plantData.ProximaFertilizacion.HasValue
            ? plantData.ProximaFertilizacion.Value.ToString("dd/MM/yyyy")
            : "En 15 días";

        return new PlantSheetDataDto(
            Id: plantData.Plant.Id,
            Nombre: plantData.Plant.Name,
            NombreCientifico: plantData.Species?.ScientificName ?? plantData.Species?.CommonName ?? plantData.Plant.Name,
            ImageUrl: plantData.Photo?.StorageKey ?? "demo/plants/default.jpg",
            Etiquetas: etiquetas,
            Descripcion: descripcion,
            Sensor: sensorInfo,
            Estado: estado,
            Luz: luzInfo,
            Humedad: humedadInfo,
            ProximaFertilizacion: proximaFert,
            Recomendaciones: recomendaciones,
            Calendario: calendario
        );
    }

    private static string MapHealthStatus(string? status) => status?.ToLowerInvariant() switch
    {
        "healthy" => "Saludable",
        "recovering" => "Recuperándose",
        "stable" => "Estable",
        "mild_stress" => "Atender",
        "worsening" => "Empeorando",
        "critical" => "Crítico",
        _ => "Sin diagnóstico"
    };

    private static string MapCategory(string? category)
    {
        if (string.IsNullOrWhiteSpace(category)) return "Otras";
        if (category.Contains("Aromát", StringComparison.OrdinalIgnoreCase)) return "Aromáticas";
        if (category.Contains("Suculen", StringComparison.OrdinalIgnoreCase)) return "Suculentas";
        if (category.Contains("Flor", StringComparison.OrdinalIgnoreCase)) return "Flores";
        if (category.Contains("Vegetal", StringComparison.OrdinalIgnoreCase)) return "Vegetales";
        return "Otras";
    }

    public async Task AddAsync(Plant plant, CancellationToken cancellationToken = default)
        => await _db.Plants.AddAsync(plant, cancellationToken);

    public async Task<IReadOnlyList<PlantClimateCandidateDto>> GetClimateCandidatesByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants
            where plant.LocationId == locationId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            join location in _db.Locations on plant.LocationId equals location.Id
            select new PlantClimateCandidateDto(
                plant.Id,
                plant.Name,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                location.Name,
                plant.Environment)
        ).ToListAsync(cancellationToken);
    }
    public async Task<IEnumerable<Plant>> GetPlantsByLocationAreaId(Guid locationAreaId, CancellationToken cancellationToken = default)
    {
        return await _db.Plants
            .Where(p => p.LocationAreaId == locationAreaId && p.ArchivedAt == null)
            .ToListAsync(cancellationToken);
    }
    public async Task AddCareEventAsync(CareEvent careEvent, CancellationToken cancellationToken = default)
    {
        await _db.CareEvents.AddAsync(careEvent, cancellationToken);
    }
}
