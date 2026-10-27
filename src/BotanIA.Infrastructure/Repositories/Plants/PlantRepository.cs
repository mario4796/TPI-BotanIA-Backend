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
            Alt: item.Photo?.AltText ?? item.Plant.Name,
            LifecycleStage : item.Plant.LifecycleStage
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
            Alt: item.Photo?.AltText ?? item.Plant.Name,
            LifecycleStage: item.Plant.LifecycleStage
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
                    .Where(p => p.PlantId == plant.Id)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .FirstOrDefault(),
            }
        ).FirstOrDefaultAsync(cancellationToken);
        if (plantData is null) return null;
        var tareasRiego = await _db.PlantTasks
            .Where(task => task.PlantId == plantId
                           && task.ActionType == "water"
                           && task.Status != "cancelled")
            .OrderBy(task => task.DueAt)
            .Take(20)
            .Select(task => new
            {
                task.Id,
                task.DueAt,
                task.Title,
                task.Status
            })
            .ToListAsync(cancellationToken);
        var regadaHoy = await _db.PlantTasks.AnyAsync(task =>
                             task.PlantId == plantId
                             && task.ActionType == "water"
                             && (task.Status == "completed" || task.Status == "skipped")
                             && task.CompletedAt >= inicioHoyUtc
                             && task.CompletedAt < inicioHoyUtc.AddDays(1),
                         cancellationToken)
                         || await _db.CareEvents.AnyAsync(
                             care => care.PlantId == plantId
                                     && care.CareType == "watering"
                                     && care.OccurredAt >= inicioHoyUtc
                                     && care.OccurredAt < inicioHoyUtc.AddDays(1),
                             cancellationToken);
        var calendarioSeed = tareasRiego
            .Select(task => new CalendarioItemDto(
                task.Id,
                task.DueAt.HasValue ? task.DueAt.Value.ToString("dd/MM") : "Pendiente",
                task.Title,
                task.Status is "completed" or "skipped" ? "#4CAF50" : "#2196F3",
                task.DueAt.HasValue && task.DueAt.Value.UtcDateTime.Date == DateTime.UtcNow.Date,
                "water",
                task.Status,
                task.DueAt))
            .ToArray();
        // pendiente de update bd: plant.seed_quantity
        const int CantidadMock = 1;
        return new SeedSheetDataDto(
            Id: plantData.Plant.Id,
            Nombre: plantData.Plant.Name,
            NombreCientifico: string.IsNullOrWhiteSpace(plantData.Species?.ScientificName)
                ? "Sin identificar"
                : plantData.Species!.ScientificName!,
            ImageUrl: "/plants/seedling.png",
            FechaSiembra: plantData.Plant.AcquiredAt?.ToString("yyyy-MM-dd")
                          ?? plantData.Plant.CreatedAt.ToString("yyyy-MM-dd"),
            Ubicacion: plantData.Location?.Name ?? "General",
            DiasEstimadosGerminacion: 14,
            RegadaHoy: regadaHoy,
            Notas: plantData.Plant.Notes ?? "",
            Cantidad: CantidadMock,
            Environment: plantData.Plant.Environment,
            PotType: plantData.Plant.PotType,
            Calendario: calendarioSeed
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

        var hoyUtc = DateTimeOffset.UtcNow;
        var startDate = hoyUtc.AddDays(-1);
        var endDate = hoyUtc.AddDays(7);

        var tareasRaw = await _db.PlantTasks
            .Where(t => t.PlantId == plantId
                        && (t.ActionType == "water" || t.ActionType == "climate")
                        && t.Status != "cancelled"
                        && t.DueAt >= startDate
                        && t.DueAt <= endDate)
            .OrderBy(t => t.DueAt)
            .Select(t => new { t.Id, t.DueAt, t.Title, t.Status, t.ActionType })
            .ToListAsync(cancellationToken);

        var culture = new System.Globalization.CultureInfo("es-AR");

        var calendario = tareasRaw
            .Select(t => new CalendarioItemDto(
                t.Id,
                t.DueAt.HasValue ? t.DueAt.Value.ToString("dddd dd", culture) : "Pendiente",
                t.Title,
                t.Status is "completed" or "skipped" ? "#4CAF50" : "#2196F3",
                t.DueAt.HasValue && t.DueAt.Value.UtcDateTime.Date == hoyUtc.Date,
                t.ActionType,
                t.Status,
                t.DueAt
            ))
            .ToList();
        var climateAlerts = await _db.Notifications
            .Where(notification => notification.TargetId == plantId
                && notification.SourceType == "weather"
                && notification.ResolvedAt == null
                && (notification.ExpectedAt ?? notification.CreatedAt) >= startDate
                && (notification.ExpectedAt ?? notification.CreatedAt) <= endDate)
            .OrderBy(notification => notification.ExpectedAt ?? notification.CreatedAt)
            .Select(notification => new
            {
                notification.Id,
                notification.Title,
                notification.ExpectedAt,
                notification.CreatedAt
            })
            .ToListAsync(cancellationToken);
        calendario.AddRange(climateAlerts.Select(alert =>
        {
            var dueAt = alert.ExpectedAt ?? alert.CreatedAt;
            return new CalendarioItemDto(
                alert.Id,
                dueAt.ToString("dddd dd", culture),
                alert.Title,
                "#2196F3",
                dueAt.UtcDateTime.Date == hoyUtc.UtcDateTime.Date,
                "climate",
                "pending",
                dueAt);
        }));
        calendario = calendario.OrderBy(item => item.DueAt).ToList();

        string acclimationStage = plantData.Plant.LifecycleStage == "juvenile" ? "true_leaves" : "cotyledons";

        return new SeedlingSheetDataDto(
            Id: plantData.Plant.Id,
            Name: plantData.Plant.Name,
            ScientificName: string.IsNullOrWhiteSpace(plantData.Species?.ScientificName) ? "Sin identificar" : plantData.Species!.ScientificName,
            Location: plantData.Location?.Name ?? "General",
            SproutDate: plantData.Plant.SeedlingStartedAt.HasValue
                ? DateOnly.FromDateTime(plantData.Plant.SeedlingStartedAt.Value.UtcDateTime)
                : plantData.Plant.AcquiredAt ?? DateOnly.FromDateTime(plantData.Plant.CreatedAt.UtcDateTime),
            ImageUrl: plantData.Photo?.StorageKey,
            Moisture: plantData.MoistureReading.HasValue ? (int?)Convert.ToInt32(Math.Round(plantData.MoistureReading.Value)) : null,
            AcclimationStage: acclimationStage,
            Calendario: calendario,
            DesarrolloSeedling: BuildSeedlingDevelopment(plantData.Plant)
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
                    .Where(p => p.PlantId == plant.Id)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .FirstOrDefault(),
                Health = _db.HealthAssessments
                    .Where(h => h.PlantId == plant.Id)
                    .OrderByDescending(h => h.AssessedAt)
                    .Select(h => h.HealthStatus)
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
        var tareasRaw = await _db.PlantTasks
            .Where(t => t.PlantId == plantId
                        && t.Status != "cancelled"
                        && (t.ActionType == "water"
                            || t.ActionType == "climate"
                            || (plantData.Plant.LifecycleStage != "seed"
                                && plantData.Plant.LifecycleStage != "seedling"
                                && t.ActionType == "diagnosis")))
            .OrderBy(t => t.DueAt)
            .Take(5)
            .Select(t => new
            {
                t.Id,
                t.DueAt,
                t.ActionType,
                t.Title,
                t.Status
            })
            .ToListAsync(cancellationToken);
        var hoy = DateTime.UtcNow.Date;
        var calendario = tareasRaw
            .Select(t => new CalendarioItemDto(
                t.Id,
                t.DueAt.HasValue ? t.DueAt.Value.ToString("dd/MM") : "Pendiente",
                t.Title,
                t.Status is "completed" or "skipped" ? "#4CAF50" : "#2196F3",
                t.DueAt.HasValue && t.DueAt.Value.UtcDateTime.Date == hoy,
                t.ActionType,
                t.Status,
                t.DueAt
            ))
            .ToList();
        var climateAlertStart = DateTimeOffset.UtcNow.AddDays(-1);
        var climateAlertEnd = DateTimeOffset.UtcNow.AddDays(7);
        var climateAlerts = await _db.Notifications
            .Where(notification => notification.TargetId == plantId
                && notification.SourceType == "weather"
                && notification.ResolvedAt == null
                && (notification.ExpectedAt ?? notification.CreatedAt) >= climateAlertStart
                && (notification.ExpectedAt ?? notification.CreatedAt) <= climateAlertEnd)
            .OrderBy(notification => notification.ExpectedAt ?? notification.CreatedAt)
            .Take(20)
            .Select(notification => new
            {
                notification.Id,
                notification.Title,
                notification.ExpectedAt,
                notification.CreatedAt
            })
            .ToListAsync(cancellationToken);
        calendario.AddRange(climateAlerts.Select(alert =>
        {
            var dueAt = alert.ExpectedAt ?? alert.CreatedAt;
            return new CalendarioItemDto(
                alert.Id,
                dueAt.ToString("dd/MM"),
                alert.Title,
                "#2196F3",
                dueAt.UtcDateTime.Date == hoy,
                "climate",
                "pending",
                dueAt);
        }));
        calendario = calendario.OrderBy(item => item.DueAt).ToList();
        var desarrolloSeedling = string.Equals(
            plantData.Plant.LifecycleStage,
            "seedling",
            StringComparison.OrdinalIgnoreCase)
            ? BuildSeedlingDevelopment(plantData.Plant)
            : null;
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
        var etiquetas = $"{(plantData.Species?.Category ?? "Planta")} • {(plantData.Plant.Environment ?? "Interior")}";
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
            Calendario: calendario,
            DesarrolloSeedling: desarrolloSeedling
        );
    }

    private static SeedlingDevelopmentDto BuildSeedlingDevelopment(Plant plant) =>
        new(
            plant.CotyledonsUnfoldedAt.HasValue,
            plant.TrueLeavesAppearedAt.HasValue,
            plant.StemHardenedAt.HasValue,
            plant.SeedlingStartedAt.HasValue
                ? Math.Max(0, 15 - (int)(DateTimeOffset.UtcNow - plant.SeedlingStartedAt.Value).TotalDays)
                : null,
            plant.TransplantedAt);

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
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants
            where plant.LocationId == locationId
                  && plant.OwnerUserId == userId
                  && plant.ArchivedAt == null
                  && plant.LifecycleStage != "seed"
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            join location in _db.Locations on plant.LocationId equals location.Id
            select new PlantClimateCandidateDto(
                plant.Id,
                plant.OwnerUserId,
                plant.Name,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                location.Name,
                 plant.Environment,
                plant.LifecycleStage)
        ).ToListAsync(cancellationToken);
    }

    public async Task AddCareEventAsync(CareEvent careEvent, CancellationToken cancellationToken = default)
    {
        await _db.CareEvents.AddAsync(careEvent, cancellationToken);
    }

    public async Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksByUserIdAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        return await _db.PlantTasks
            .Where(task => task.Status != "cancelled" && task.DueAt.HasValue)
            .Join(
                _db.Plants.Where(plant => plant.OwnerUserId == userId && plant.ArchivedAt == null),
                task => task.PlantId,
                plant => plant.Id,
                (task, plant) => new { Task = task, Plant = plant })
            .Where(item =>
                (!from.HasValue || item.Task.DueAt >= from)
                && (!to.HasValue || item.Task.DueAt <= to)
                && (item.Task.ActionType == "water"
                    || (item.Task.ActionType == "diagnosis"
                        && item.Plant.LifecycleStage != "seed"
                        && item.Plant.LifecycleStage != "seedling")))
            .OrderBy(item => item.Task.DueAt)
            .Select(item => new PlantTaskListItemDto(
                item.Task.Id,
                item.Plant.Id,
                item.Plant.Name,
                item.Task.ActionType,
                item.Task.Title,
                item.Task.Instructions,
                item.Task.Status,
                item.Task.DueAt))
            .Take(100)
            .ToListAsync(cancellationToken);
    }
}
