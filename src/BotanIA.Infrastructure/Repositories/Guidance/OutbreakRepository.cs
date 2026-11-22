using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Guidance;

public sealed class OutbreakRepository : IOutbreakRepository
{
    private readonly BotanIADbContext _db;

    public OutbreakRepository(BotanIADbContext db) => _db = db;

    public async Task<IReadOnlyList<OutbreakCaseSample>> ListRecentCasesByLocalityAndConditionAsync(
        string localityGeorefId,
        string conditionCode,
        DateTimeOffset sinceUtc,
        decimal minConfidence,
        CancellationToken cancellationToken = default)
    {
        return await (
            from assessment in _db.HealthAssessments.AsNoTracking()
            join plant in _db.Plants.AsNoTracking() on assessment.PlantId equals plant.Id
            join location in _db.Locations.AsNoTracking() on plant.LocationId equals location.Id
            join species in _db.Species.AsNoTracking() on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            where assessment.ConditionCode == conditionCode
                  && assessment.AssessedAt >= sinceUtc
                  && assessment.Confidence != null
                  && assessment.Confidence >= minConfidence
                  && plant.ArchivedAt == null
                  && location.ArchivedAt == null
                  && location.LocalityGeorefId == localityGeorefId
            orderby assessment.AssessedAt descending
            select new OutbreakCaseSample(
                assessment.Id,
                plant.Id,
                plant.OwnerUserId,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                assessment.AssessedAt)
        ).ToListAsync(cancellationToken);
    }

    public Task<InfectionOutbreak?> GetActiveByLocalityAndConditionAsync(
        string localityGeorefId,
        string conditionCode,
        CancellationToken cancellationToken = default)
    {
        return _db.InfectionOutbreaks
            .FirstOrDefaultAsync(
                o => o.LocalityGeorefId == localityGeorefId
                     && o.ConditionCode == conditionCode
                     && o.Status == "active",
                cancellationToken);
    }

    public async Task<IReadOnlyList<InfectionOutbreak>> ListActiveByLocalityAsync(
        string localityGeorefId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        return await _db.InfectionOutbreaks
            .AsNoTracking()
            .Where(o => o.LocalityGeorefId == localityGeorefId
                        && o.Status == "active"
                        && o.ExpiresAt > nowUtc)
            .OrderByDescending(o => o.LastCaseAt)
            .ThenByDescending(o => o.AffectedUsersCount)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OutbreakRecipientPlantCandidate>> ListActivePlantCandidatesByLocalityAsync(
        string localityGeorefId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants.AsNoTracking()
            join location in _db.Locations.AsNoTracking() on plant.LocationId equals location.Id
            join user in _db.Users.AsNoTracking() on plant.OwnerUserId equals user.Id
            join species in _db.Species.AsNoTracking() on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            where plant.ArchivedAt == null
                  && plant.LifecycleStage != "seed"
                  && location.ArchivedAt == null
                  && location.LocalityGeorefId == localityGeorefId
                  && user.DisabledAt == null
            select new OutbreakRecipientPlantCandidate(
                plant.OwnerUserId,
                plant.Id,
                plant.Name,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                species != null ? species.Category : null,
                plant.Environment)
        ).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<OutbreakRecipientPlantCandidate>> ListUserActivePlantCandidatesByLocationAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants.AsNoTracking()
            join species in _db.Species.AsNoTracking() on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            where plant.OwnerUserId == userId
                  && plant.LocationId == locationId
                  && plant.ArchivedAt == null
                  && plant.LifecycleStage != "seed"
            select new OutbreakRecipientPlantCandidate(
                plant.OwnerUserId,
                plant.Id,
                plant.Name,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                species != null ? species.Category : null,
                plant.Environment)
        ).ToListAsync(cancellationToken);
    }

    public async Task<HashSet<Guid>> ListNotifiedUserIdsForOutbreakAsync(
        Guid outbreakId,
        CancellationToken cancellationToken = default)
    {
        var ids = await _db.Notifications
            .AsNoTracking()
            .Where(n => n.SourceType == "outbreak" && n.SourceId == outbreakId)
            .Select(n => n.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public async Task AddOutbreakAsync(
        InfectionOutbreak outbreak,
        CancellationToken cancellationToken = default)
    {
        await _db.InfectionOutbreaks.AddAsync(outbreak, cancellationToken);
    }

    public async Task<int> ExpireStaleOutbreaksAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default)
    {
        var stale = await _db.InfectionOutbreaks
            .Where(o => o.Status == "active" && o.ExpiresAt <= nowUtc)
            .ToListAsync(cancellationToken);

        foreach (var outbreak in stale)
        {
            outbreak.Status = "expired";
            outbreak.UpdatedAt = nowUtc;
        }

        return stale.Count;
    }
}
