using System.Text.Json;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Plants;

public sealed class PlantTimelineService(BotanIADbContext db) : IPlantTimelineService
{
    public async Task<PlantTimelineDto?> GetAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default)
    {
        var plant = await db.Plants.FirstOrDefaultAsync(
            item => item.Id == plantId && item.OwnerUserId == userId, cancellationToken);
        if (plant is null)
            return null;

        await EnsureRegistrationAsync(plant, cancellationToken);

        var photos = await db.PlantPhotos.AsNoTracking()
            .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
            .ToListAsync(cancellationToken);
        var species = plant.SpeciesId is Guid speciesId
            ? await db.Species.AsNoTracking().FirstOrDefaultAsync(item => item.Id == speciesId, cancellationToken)
            : null;
        var locationName = await db.Locations.AsNoTracking()
            .Where(location => location.Id == plant.LocationId)
            .Select(location => location.Name)
            .FirstOrDefaultAsync(cancellationToken);
        var areaName = plant.LocationAreaId is Guid areaId
            ? await db.LocationAreas.AsNoTracking()
                .Where(area => area.Id == areaId)
                .Select(area => area.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var assessments = await db.HealthAssessments.AsNoTracking()
            .Where(assessment => assessment.PlantId == plant.Id && assessment.HealthStatus != "unknown")
            .OrderByDescending(assessment => assessment.AssessedAt)
            .ThenByDescending(assessment => assessment.Id)
            .ToListAsync(cancellationToken);
        var assessmentIds = assessments.Select(assessment => assessment.Id).ToArray();
        var recommendations = await db.Recommendations.AsNoTracking()
            .Where(recommendation => recommendation.HealthAssessmentId != null
                && assessmentIds.Contains(recommendation.HealthAssessmentId.Value)
                && recommendation.Status != "dismissed")
            .ToListAsync(cancellationToken);
        var runIds = assessments.Where(assessment => assessment.AiRunId != null)
            .Select(assessment => assessment.AiRunId!.Value)
            .ToArray();
        var runs = await db.AiRuns.AsNoTracking()
            .Where(run => runIds.Contains(run.Id))
            .ToListAsync(cancellationToken);
        var notes = await (
            from note in db.PlantObservations.AsNoTracking()
            join author in db.Users.AsNoTracking() on note.AuthorUserId equals author.Id
            where assessmentIds.Contains(note.HealthAssessmentId)
            orderby note.CreatedAt
            select new { note.Id, note.HealthAssessmentId, note.Note, note.CreatedAt, author.DisplayName }
        ).ToListAsync(cancellationToken);

        var profile = photos.FirstOrDefault(photo => photo.Kind == "profile") ?? photos.FirstOrDefault();
        var header = new PlantTimelinePlantDto(
            plant.Name,
            species?.ScientificName ?? species?.CommonName ?? plant.Name,
            profile?.StorageKey,
            profile?.AltText ?? plant.Name,
            "HISTORIAL",
            LocationLabel(areaName, locationName, plant.PotType),
            $"/ficha/{plant.Id}");

        var milestones = assessments.Select(assessment =>
        {
            var photo = PhotoFor(assessment, photos);
            var linked = recommendations.Where(recommendation => recommendation.HealthAssessmentId == assessment.Id).ToList();
            var band = PlantTimelineRules.Band(assessment.HealthStatus);
            return new PlantTimelineMilestoneDto(
                assessment.Id,
                assessment.AssessedAt,
                band,
                $"{Tone(band)} ({assessment.ConditionLabel ?? FallbackLabel(assessment.HealthStatus)})",
                SourceLabel(assessment),
                ActionBadge(assessment, linked),
                band == "healthy" ? "Óptimo" : null,
                assessment.Summary,
                Protocol(assessment, linked, runs),
                photo is not null,
                photo?.StorageKey,
                photo is null ? null : assessment.Summary,
                Telemetry(assessment),
                notes.Where(note => note.HealthAssessmentId == assessment.Id)
                    .Select(note => new PlantTimelineObservationDto(
                        note.Id,
                        string.IsNullOrWhiteSpace(note.DisplayName) ? "Mi jardín" : note.DisplayName.Trim(),
                        note.CreatedAt,
                        note.Note))
                    .ToArray(),
                Placeholder(band));
        }).ToArray();

        return new PlantTimelineDto(header, milestones);
    }

    public async Task<PlantTimelineObservationDto?> AddObservationAsync(
        Guid plantId,
        Guid assessmentId,
        Guid userId,
        string text,
        CancellationToken cancellationToken = default)
    {
        var ownsPlant = await db.Plants.AnyAsync(
            plant => plant.Id == plantId && plant.OwnerUserId == userId, cancellationToken);
        var assessment = await db.HealthAssessments.FirstOrDefaultAsync(
            item => item.Id == assessmentId && item.PlantId == plantId, cancellationToken);
        if (!ownsPlant || assessment is null)
            return null;

        var author = await db.Users.Where(user => user.Id == userId)
            .Select(user => user.DisplayName)
            .FirstAsync(cancellationToken);
        var note = new PlantObservation
        {
            PlantId = plantId,
            HealthAssessmentId = assessmentId,
            AuthorUserId = userId,
            Note = text.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.PlantObservations.Add(note);
        await db.SaveChangesAsync(cancellationToken);
        return new PlantTimelineObservationDto(
            note.Id,
            string.IsNullOrWhiteSpace(author) ? "Mi jardín" : author.Trim(),
            note.CreatedAt,
            note.Note);
    }

    private async Task EnsureRegistrationAsync(Plant plant, CancellationToken cancellationToken)
    {
        var exists = await db.HealthAssessments.AnyAsync(
            assessment => assessment.PlantId == plant.Id && assessment.TriggerCode == "registration",
            cancellationToken);
        if (exists)
            return;

        var profile = await db.PlantPhotos
            .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null && photo.Kind == "profile")
            .OrderByDescending(photo => photo.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var registeredStatus = profile?.HealthStatus;

        db.HealthAssessments.Add(new HealthAssessment
        {
            PlantId = plant.Id,
            PhotoId = profile?.Id,
            HealthStatus = registeredStatus is "healthy" or "stable" or "recovering" or "mild_stress" or "worsening" or "critical"
                ? registeredStatus
                : "healthy",
            Summary = profile?.HealthSummary ?? "Alta de la ficha. Se registró la planta en su ubicación actual.",
            Source = "human",
            ConditionLabel = "Registro inicial",
            TriggerCode = "registration",
            AssessedAt = plant.CreatedAt
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }

    private static PlantPhoto? PhotoFor(HealthAssessment assessment, IReadOnlyList<PlantPhoto> photos)
    {
        if (assessment.PhotoId is Guid photoId)
            return photos.FirstOrDefault(photo => photo.Id == photoId);
        return photos.FirstOrDefault(photo => photo.Kind == "diagnosis" && photo.CapturedAt == assessment.AssessedAt);
    }

    private static PlantTimelineProtocolDto? Protocol(
        HealthAssessment assessment,
        IReadOnlyList<Recommendation> recommendations,
        IReadOnlyList<AiRun> runs)
    {
        var recommendation = recommendations.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item.Instructions));
        if (recommendation is not null)
            return new(recommendation.Reason, recommendation.Instructions!);

        var run = runs.FirstOrDefault(item => item.Id == assessment.AiRunId);
        var advice = FirstRecommendation(run?.ValidatedResult);
        return advice is null ? null : new(DefaultProtocolTitle(assessment.HealthStatus), advice);
    }

    private static string? FirstRecommendation(JsonDocument? document)
    {
        if (document is null)
            return null;
        var root = document.RootElement;
        if (!root.TryGetProperty("Recommendations", out var list) && !root.TryGetProperty("recommendations", out list))
            return null;
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
            return null;
        var text = list[0].GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static PlantTimelineTelemetryDto? Telemetry(HealthAssessment assessment) =>
        assessment.SoilMoisture is null && assessment.LightPercent is null && assessment.TemperatureC is null
            ? null
            : new(assessment.SoilMoisture, assessment.LightPercent, assessment.TemperatureC);

    private static string? ActionBadge(HealthAssessment assessment, IReadOnlyList<Recommendation> recommendations)
    {
        if (recommendations.Count > 0)
        {
            var rescue = recommendations.Any(item => item.Priority == "urgent" || item.ActionType == "rescue");
            var label = rescue
                ? recommendations.Count == 1 ? "Acción de rescate" : "Acciones de rescate"
                : recommendations.Count == 1 ? "Alerta preventiva" : "Alertas preventivas";
            return $"{recommendations.Count} {label}";
        }

        return PlantTimelineRules.Band(assessment.HealthStatus) switch
        {
            "critical" when assessment.Source == "ai" => "1 Acción de rescate",
            "attention" when assessment.Source == "ai" => "1 Alerta preventiva",
            _ => null
        };
    }

    private static string SourceLabel(HealthAssessment assessment) => assessment.TriggerCode switch
    {
        "registration" => "Registro inicial",
        "sensor" => "Alerta automática",
        "photo_diagnosis" => "Diagnóstico por foto",
        _ => assessment.Source switch
        {
            "rule" => "Alerta automática",
            "ai" => "Diagnóstico por foto",
            _ => "Registro inicial"
        }
    };

    private static string Tone(string band) => band switch
    {
        "critical" => "Crítico",
        "attention" => "Atención",
        _ => "Saludable"
    };

    private static string FallbackLabel(string status) => status switch
    {
        "critical" => "Estado crítico",
        "worsening" => "Empeorando",
        "mild_stress" => "Estrés leve",
        "recovering" => "En recuperación",
        "stable" => "Estable",
        _ => "Estado inicial"
    };

    private static string DefaultProtocolTitle(string status) =>
        PlantTimelineRules.Band(status) == "critical" ? "Protocolo de recuperación" : "Alerta preventiva";

    private static string Placeholder(string band) => band switch
    {
        "critical" => "Registrar observación sobre este estado crítico...",
        "attention" => "Registrar observación sobre este estado...",
        _ => "Registrar observación sobre este estado saludable..."
    };

    private static string LocationLabel(string? area, string? location, string? pot)
    {
        var place = string.IsNullOrWhiteSpace(area) ? location : area;
        place = string.IsNullOrWhiteSpace(place) ? "Sin ubicación" : place.Trim();
        if (string.IsNullOrWhiteSpace(pot))
            return place;
        var potLabel = pot.Trim();
        if (!potLabel.StartsWith("En ", StringComparison.OrdinalIgnoreCase))
            potLabel = $"En {potLabel.ToLowerInvariant()}";
        return $"{place} · {potLabel}";
    }
}