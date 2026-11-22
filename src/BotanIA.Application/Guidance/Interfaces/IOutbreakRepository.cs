using BotanIA.Application.Guidance.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IOutbreakRepository
{
    Task<IReadOnlyList<OutbreakCaseSample>> ListRecentCasesByLocalityAndConditionAsync(
        string localityGeorefId,
        string conditionCode,
        DateTimeOffset sinceUtc,
        decimal minConfidence,
        CancellationToken cancellationToken = default);

    Task<InfectionOutbreak?> GetActiveByLocalityAndConditionAsync(
        string localityGeorefId,
        string conditionCode,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InfectionOutbreak>> ListActiveByLocalityAsync(
        string localityGeorefId,
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OutbreakRecipientPlantCandidate>> ListActivePlantCandidatesByLocalityAsync(
        string localityGeorefId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OutbreakRecipientPlantCandidate>> ListUserActivePlantCandidatesByLocationAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<HashSet<Guid>> ListNotifiedUserIdsForOutbreakAsync(
        Guid outbreakId,
        CancellationToken cancellationToken = default);

    Task AddOutbreakAsync(
        InfectionOutbreak outbreak,
        CancellationToken cancellationToken = default);

    Task<int> ExpireStaleOutbreaksAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken = default);
}
