using System.Text.Json;
using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Guidance;

public sealed class EvaluationFeedbackRepository(BotanIADbContext db) : IEvaluationFeedbackRepository
{
    public async Task<AuthorizedEvaluationTarget?> GetAuthorizedEvaluationAsync(
        Guid evaluationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var run = await db.AiRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == evaluationId, cancellationToken);
        if (run is null)
        {
            return null;
        }

        Guid resolvedLocationId;
        if (run.PlantId is Guid plantId)
        {
            var plant = await db.Plants
                .AsNoTracking()
                .Where(x => x.Id == plantId && x.OwnerUserId == userId)
                .Select(x => new { x.LocationId })
                .FirstOrDefaultAsync(cancellationToken);
            if (plant is null)
            {
                return null;
            }

            resolvedLocationId = run.LocationId ?? plant.LocationId;
        }
        else if (run.LocationId is Guid locationId)
        {
            var ownsLocation = await db.Locations
                .AsNoTracking()
                .AnyAsync(x => x.Id == locationId && x.OwnerUserId == userId, cancellationToken);
            if (!ownsLocation)
            {
                return null;
            }

            resolvedLocationId = locationId;
        }
        else
        {
            return null;
        }

        return new AuthorizedEvaluationTarget(
            run.Id,
            run.Purpose,
            run.Status,
            resolvedLocationId,
            run.PlantId,
            run.RequestedAt,
            run.CompletedAt,
            run.Confidence,
            run.PromptVersion,
            run.ContextVersion,
            run.ValidatedResult?.RootElement.Clone(),
            ExtractSnapshotPlantIds(run.ContextSnapshotJson));
    }

    public Task<bool> PlantBelongsToLocationAsync(
        Guid plantId,
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.Plants
            .AsNoTracking()
            .AnyAsync(
                x => x.Id == plantId
                    && x.LocationId == locationId
                    && x.OwnerUserId == userId
                    && x.ArchivedAt == null,
                cancellationToken);

    public Task<EvaluationFeedback?> GetAsync(
        Guid evaluationId,
        Guid authorUserId,
        Guid? plantId,
        CancellationToken cancellationToken = default) =>
        db.EvaluationFeedbacks.FirstOrDefaultAsync(
            x => x.EvaluationId == evaluationId
                && x.AuthorUserId == authorUserId
                && x.PlantId == plantId,
            cancellationToken);

    public async Task<IReadOnlyList<EvaluationFeedback>> ListByEvaluationAsync(
        Guid evaluationId,
        Guid authorUserId,
        CancellationToken cancellationToken = default) =>
        await db.EvaluationFeedbacks
            .AsNoTracking()
            .Where(x => x.EvaluationId == evaluationId && x.AuthorUserId == authorUserId)
            .OrderByDescending(x => x.UpdatedAt)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(
        EvaluationFeedback feedback,
        CancellationToken cancellationToken = default) =>
        await db.EvaluationFeedbacks.AddAsync(feedback, cancellationToken);

    public void Remove(EvaluationFeedback feedback) =>
        db.EvaluationFeedbacks.Remove(feedback);

    private static IReadOnlySet<Guid>? ExtractSnapshotPlantIds(JsonDocument? snapshot)
    {
        if (snapshot is null || snapshot.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!TryGetPropertyIgnoreCase(snapshot.RootElement, "plants", out var plantsElement)
            || plantsElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var ids = new HashSet<Guid>();
        foreach (var item in plantsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if ((TryGetPropertyIgnoreCase(item, "plantId", out var idElement)
                    || TryGetPropertyIgnoreCase(item, "id", out idElement))
                && idElement.ValueKind == JsonValueKind.String
                && Guid.TryParse(idElement.GetString(), out var parsedId))
            {
                ids.Add(parsedId);
            }
        }

        return ids;
    }

    private static bool TryGetPropertyIgnoreCase(
        JsonElement element,
        string propertyName,
        out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }
}
