using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantPhotoRepository : IPlantPhotoRepository
{
    private readonly BotanIADbContext _db;

    public PlantPhotoRepository(BotanIADbContext db) => _db = db;

    public Task<PlantPhoto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.PlantPhotos.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<PlantPhoto?> GetComparisonReferencePhotoAsync(
        Guid plantId,
        CancellationToken cancellationToken = default)
        => _db.PlantPhotos
            .Where(x => x.PlantId == plantId
                && x.ArchivedAt == null
                && (x.Kind == "profile" || x.Kind == "diagnosis"))
            .OrderByDescending(x => x.CapturedAt ?? x.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AddAsync(PlantPhoto photo, CancellationToken cancellationToken = default)
        => await _db.PlantPhotos.AddAsync(photo, cancellationToken);

    public async Task RemoveWithRelatedDiagnosisAsync(
        PlantPhoto photo,
        CancellationToken cancellationToken = default)
    {
        var followUpRuns = await _db.AiRuns
            .Where(run => run.PlantId == photo.PlantId && run.Purpose == "follow_up")
            .ToListAsync(cancellationToken);
        var relatedRunIds = followUpRuns
            .Where(run => ResultReferencesPhoto(run.ValidatedResult, photo.StorageKey))
            .Select(run => run.Id)
            .ToArray();

        if (relatedRunIds.Length > 0)
        {
            var feedbacks = await _db.EvaluationFeedbacks
                .Where(feedback => relatedRunIds.Contains(feedback.EvaluationId))
                .ToListAsync(cancellationToken);
            var assessments = await _db.HealthAssessments
                .Where(assessment => assessment.AiRunId.HasValue
                    && relatedRunIds.Contains(assessment.AiRunId.Value))
                .ToListAsync(cancellationToken);
            _db.EvaluationFeedbacks.RemoveRange(feedbacks);
            _db.HealthAssessments.RemoveRange(assessments);
            _db.AiRuns.RemoveRange(followUpRuns.Where(run => relatedRunIds.Contains(run.Id)));
        }

        _db.PlantPhotos.Remove(photo);
    }

    private static bool ResultReferencesPhoto(JsonDocument? result, string storageKey)
    {
        if (result is null || result.RootElement.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (var property in result.RootElement.EnumerateObject())
        {
            if (string.Equals(property.Name, "currentPhotoStorageKey", StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String
                && string.Equals(property.Value.GetString(), storageKey, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
