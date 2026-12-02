using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantTimelineRepository(BotanIADbContext db) : IPlantTimelineRepository
{
    public Task<Plant?> GetOwnedPlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return db.Plants
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == plantId && item.OwnerUserId == userId,
                cancellationToken);
    }

    public Task<bool> HasRegistrationAssessmentAsync(
        Guid plantId,
        CancellationToken cancellationToken = default)
    {
        return db.HealthAssessments.AnyAsync(
            assessment => assessment.PlantId == plantId && assessment.TriggerCode == "registration",
            cancellationToken);
    }

    public Task<PlantPhoto?> GetLatestActiveProfilePhotoAsync(
        Guid plantId,
        CancellationToken cancellationToken = default)
    {
        return db.PlantPhotos
            .AsNoTracking()
            .Where(photo => photo.PlantId == plantId && photo.ArchivedAt == null && photo.Kind == "profile")
            .OrderByDescending(photo => photo.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task TryAddRegistrationAssessmentAsync(
        HealthAssessment assessment,
        CancellationToken cancellationToken = default)
    {
        db.HealthAssessments.Add(assessment);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Una solicitud concurrente pudo haber insertado el registro inicial antes.
            db.ChangeTracker.Clear();
        }
    }

    public async Task<PlantTimelineSourceData> GetSourceDataAsync(
        Plant plant,
        CancellationToken cancellationToken = default)
    {
        var photos = await db.PlantPhotos.AsNoTracking()
            .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
            .ToListAsync(cancellationToken);

        var species = plant.SpeciesId is Guid speciesId
            ? await db.Species.AsNoTracking()
                .Where(item => item.Id == speciesId)
                .Select(item => new { item.ScientificName, item.CommonName })
                .FirstOrDefaultAsync(cancellationToken)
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
        var recommendations = assessmentIds.Length == 0
            ? []
            : await db.Recommendations.AsNoTracking()
                .Where(recommendation => recommendation.HealthAssessmentId != null
                    && assessmentIds.Contains(recommendation.HealthAssessmentId.Value)
                    && recommendation.Status != "dismissed")
                .ToListAsync(cancellationToken);

        var runIds = assessments.Where(assessment => assessment.AiRunId != null)
            .Select(assessment => assessment.AiRunId!.Value)
            .Distinct()
            .ToArray();

        var runs = runIds.Length == 0
            ? []
            : await db.AiRuns.AsNoTracking()
                .Where(run => runIds.Contains(run.Id))
                .ToListAsync(cancellationToken);

        var observations = assessmentIds.Length == 0
            ? []
            : await (
                from note in db.PlantObservations.AsNoTracking()
                join author in db.Users.AsNoTracking() on note.AuthorUserId equals author.Id
                where assessmentIds.Contains(note.HealthAssessmentId)
                orderby note.CreatedAt
                select new PlantTimelineObservationRecord(
                    note.Id,
                    note.HealthAssessmentId,
                    note.Note,
                    note.CreatedAt,
                    author.DisplayName)
            ).ToListAsync(cancellationToken);

        var feedbacks = runIds.Length == 0
            ? []
            : await db.EvaluationFeedbacks
                .AsNoTracking()
                .Where(feedback => runIds.Contains(feedback.EvaluationId)
                    && feedback.AuthorUserId == plant.OwnerUserId
                    && feedback.PlantId == plant.Id)
                .ToListAsync(cancellationToken);

        var careEvents = await db.CareEvents
            .AsNoTracking()
            .Where(care => care.PlantId == plant.Id)
            .OrderByDescending(care => care.OccurredAt)
            .ThenByDescending(care => care.Id)
            .ToListAsync(cancellationToken);

        var completedTasks = await db.PlantTasks
            .AsNoTracking()
            .Where(task => task.PlantId == plant.Id && task.Status == "completed")
            .OrderByDescending(task => task.CompletedAt ?? task.UpdatedAt)
            .ThenByDescending(task => task.Id)
            .ToListAsync(cancellationToken);

        var pendingTasks = await db.PlantTasks
            .AsNoTracking()
            .Where(task => task.PlantId == plant.Id && task.Status == "pending")
            .OrderByDescending(task => task.DueAt ?? task.CreatedAt)
            .ThenByDescending(task => task.Id)
            .ToListAsync(cancellationToken);

        return new PlantTimelineSourceData(
            species?.ScientificName,
            species?.CommonName,
            locationName,
            areaName,
            photos,
            assessments,
            recommendations,
            runs,
            observations,
            feedbacks,
            careEvents,
            completedTasks,
            pendingTasks);
    }

    public async Task<bool> AssessmentExistsForOwnedPlantAsync(
        Guid plantId,
        Guid assessmentId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var ownsPlant = await db.Plants.AnyAsync(
            plant => plant.Id == plantId && plant.OwnerUserId == userId,
            cancellationToken);
        if (!ownsPlant)
            return false;

        return await db.HealthAssessments.AnyAsync(
            item => item.Id == assessmentId && item.PlantId == plantId,
            cancellationToken);
    }

    public Task<string?> GetUserDisplayNameAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return db.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => (string?)user.DisplayName)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task AddObservationAsync(
        PlantObservation observation,
        CancellationToken cancellationToken = default)
    {
        await db.PlantObservations.AddAsync(observation, cancellationToken);
    }
}
