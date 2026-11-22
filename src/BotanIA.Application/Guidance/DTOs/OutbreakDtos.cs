namespace BotanIA.Application.Guidance.DTOs;

public sealed record OutbreakCaseSample(
    Guid AssessmentId,
    Guid PlantId,
    Guid OwnerUserId,
    string? SpeciesCommonName,
    string? SpeciesScientificName,
    DateTimeOffset AssessedAt);

public sealed record OutbreakRecipientPlantCandidate(
    Guid UserId,
    Guid PlantId,
    string PlantName,
    string? SpeciesCommonName,
    string? SpeciesScientificName,
    string? SpeciesCategory,
    string? Environment);

public sealed record ExposedPlantDto(
    Guid PlantId,
    string PlantName,
    bool ExactSpeciesMatch);

public sealed record ActiveOutbreakDto(
    Guid Id,
    string ConditionCode,
    string ConditionName,
    string ConditionKind,
    string LocalityName,
    string ProvinceName,
    int AffectedUsersCount,
    int CasesCount,
    string? PrimarySpeciesName,
    string? WeatherContext,
    DateTimeOffset DetectedAt,
    DateTimeOffset LastCaseAt,
    DateTimeOffset ExpiresAt,
    IReadOnlyList<string> PreventiveTips,
    IReadOnlyList<ExposedPlantDto> ExposedPlants);

public enum ActiveOutbreaksQueryStatus
{
    Success,
    LocationNotFound
}

public sealed record ActiveOutbreaksQueryResult(
    ActiveOutbreaksQueryStatus Status,
    IReadOnlyList<ActiveOutbreakDto> Outbreaks);
