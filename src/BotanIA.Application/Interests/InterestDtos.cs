namespace BotanIA.Application.Interests;

public sealed record InterestItemDto(
    Guid Id,
    string CommonName,
    string? ScientificName,
    string? Category,
    string Confidence,
    string? Habit,
    string? VisualDiagnosis,
    string WaterDemand,
    string? RecommendedLight,
    string? RecommendedSubstrate,
    string? WateringCriteria,
    IReadOnlyList<string> Warnings,
    string? PhotoStorageKey,
    DateTimeOffset CreatedAt);

public sealed record CreateInterestCommand(
    Guid OwnerUserId,
    string CommonName,
    string? ScientificName,
    string? Category,
    string Confidence,
    string? Habit,
    string? VisualDiagnosis,
    string WaterDemand,
    string? RecommendedLight,
    string? RecommendedSubstrate,
    string? WateringCriteria,
    IReadOnlyList<string> Warnings,
    Stream? Photo,
    string? PhotoContentType);
