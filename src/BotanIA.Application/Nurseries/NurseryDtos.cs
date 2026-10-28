namespace BotanIA.Application.Nurseries;

public sealed record NearbyNurseriesDto(
    NurseryOriginDto Origin,
    double RadiusKm,
    IReadOnlyList<NurserySummaryDto> Nurseries);

public sealed record NurseryOriginDto(
    Guid LocationId,
    string Name,
    string City,
    decimal Latitude,
    decimal Longitude);

public sealed record NurserySummaryDto(
    Guid Id,
    string Name,
    string Address,
    decimal Latitude,
    decimal Longitude,
    double DistanceKm,
    string HoursLabel,
    IReadOnlyList<string> Categories,
    decimal? Rating,
    int ReviewCount,
    bool IsNearest);

public sealed record NurseryReviewsDto(
    Guid NurseryId,
    string Name,
    decimal? Rating,
    int ReviewCount,
    IReadOnlyList<NurseryReviewDto> Reviews);

public sealed record NurseryReviewDto(
    Guid Id,
    string AuthorName,
    int Rating,
    string Comment,
    DateTimeOffset CreatedAt);