using System.Globalization;
using System.Text.Json;
using BotanIA.Application.Plants;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed partial class PlantReadRepository
{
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
                Location = l
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (plantData is null) return null;

        var tareasRiego = await _db.PlantTasks
            .Where(task => task.PlantId == plantId
                           && task.ActionType == "water"
                           && task.Status != "cancelled")
            .OrderBy(task => task.DueAt)
            .Take(20)
            .Select(task => new { task.Id, task.DueAt, task.Title, task.Status })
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

        var todayUtc = DateTime.UtcNow.Date;
        var calendarioSeed = tareasRiego
            .Select(task => PlantReadMappers.ToCalendarioItemDto(
                task.Id,
                task.DueAt,
                task.Title,
                "water",
                task.Status,
                todayUtc,
                "dd/MM"))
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
                        && t.ActionType == "water"
                        && t.Status != "cancelled"
                        && t.DueAt >= startDate
                        && t.DueAt <= endDate)
            .OrderBy(t => t.DueAt)
            .Select(t => new { t.Id, t.DueAt, t.Title, t.Status, t.ActionType })
            .ToListAsync(cancellationToken);

        var culture = new CultureInfo("es-AR");
        var calendario = tareasRaw
            .Select(t => PlantReadMappers.ToCalendarioItemDto(
                t.Id,
                t.DueAt,
                t.Title,
                t.ActionType,
                t.Status,
                hoyUtc.Date,
                "dddd dd",
                culture))
            .OrderBy(item => item.DueAt)
            .ToList();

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
            DesarrolloSeedling: PlantReadMappers.BuildSeedlingDevelopment(plantData.Plant)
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
                            || (t.ActionType == "diagnosis"
                                && plantData.Plant.LifecycleStage != "seed"
                                && plantData.Plant.LifecycleStage != "seedling")))
            .OrderBy(t => t.DueAt)
            .Take(5)
            .Select(t => new { t.Id, t.DueAt, t.ActionType, t.Title, t.Status, t.CompletedByCareEventId })
            .ToListAsync(cancellationToken);

        var careEventIds = tareasRaw
            .Where(t => t.CompletedByCareEventId.HasValue)
            .Select(t => t.CompletedByCareEventId!.Value)
            .Distinct()
            .ToList();

        var careEventIdsWithNotes = careEventIds.Count > 0
            ? (await _db.CareEvents
                .AsNoTracking()
                .Where(c => careEventIds.Contains(c.Id) && c.Notes != null && c.Notes.Trim() != "")
                .Select(c => c.Id)
                .ToListAsync(cancellationToken))
                .ToHashSet()
            : new HashSet<Guid>();

        var hoy = DateTime.UtcNow.Date;
        var calendario = tareasRaw
            .Select(t => PlantReadMappers.ToCalendarioItemDto(
                t.Id,
                t.DueAt,
                t.Title,
                t.ActionType,
                t.Status,
                hoy,
                "dd/MM",
                hasCareNote: t.CompletedByCareEventId.HasValue && careEventIdsWithNotes.Contains(t.CompletedByCareEventId.Value)))
            .OrderBy(item => item.DueAt)
            .ToList();

        var desarrolloSeedling = string.Equals(
            plantData.Plant.LifecycleStage,
            "seedling",
            StringComparison.OrdinalIgnoreCase)
            ? PlantReadMappers.BuildSeedlingDevelopment(plantData.Plant)
            : null;

        using var identificationResult = await _db.AiRuns
            .AsNoTracking()
            .Where(run => run.PlantId == plantId
                          && run.Purpose == "species_identification"
                          && run.Status == "completed")
            .OrderByDescending(run => run.CompletedAt ?? run.RequestedAt)
            .Select(run => run.ValidatedResult)
            .FirstOrDefaultAsync(cancellationToken);

        var cuidadosRecomendados = new CuidadosRecomendadosDto(
            Luz: ReadCareRecommendation(identificationResult, "luzRecomendada"),
            HumedadSuelo: ReadCareRecommendation(identificationResult, "humedadSueloRecomendada"),
            TemperaturaAmbiente: ReadCareRecommendation(identificationResult, "temperaturaAmbienteRecomendada"),
            HumedadAmbiente: ReadCareRecommendation(identificationResult, "humedadAmbienteRecomendada")
        );
        var sensorInfo = new SensorInfoDto(
            Conectado: !string.IsNullOrEmpty(plantData.DeviceId),
            IdUnidad: plantData.DeviceId
        );

        var estado = PlantReadMappers.MapHealthStatus(plantData.Health);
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
            CuidadosRecomendados: cuidadosRecomendados,
            ProximaFertilizacion: proximaFert,
            Recomendaciones: recomendaciones,
            Calendario: calendario,
            DesarrolloSeedling: desarrolloSeedling
        );
    }

    private static string? ReadCareRecommendation(JsonDocument? result, string propertyName)
    {
        if (result is null
            || !result.RootElement.TryGetProperty("fichaPlanta", out var careSheet)
            || careSheet.ValueKind != JsonValueKind.Object
            || !careSheet.TryGetProperty(propertyName, out var recommendation)
            || recommendation.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var value = recommendation.GetString()?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
