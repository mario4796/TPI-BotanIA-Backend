namespace BotanIA.Application.Nurseries;

public interface INurseryPlacesProvider
{
    Task<IReadOnlyList<NurseryPlace>> SearchAsync(
        decimal latitude,
        decimal longitude,
        int radiusMeters,
        CancellationToken cancellationToken = default);

    Task<NurseryPlaceReviews> GetReviewsAsync(
        string placeId,
        CancellationToken cancellationToken = default);
}

public sealed record NurseryPlace(
    string PlaceId,
    string Name,
    string Address,
    decimal Latitude,
    decimal Longitude,
    string HoursLabel,
    string Category,
    decimal? Rating,
    int ReviewCount,
    string? GoogleMapsUri);

public sealed record NurseryPlaceReview(
    string SourceId,
    string AuthorName,
    string? AuthorUri,
    int Rating,
    string Comment,
    DateTimeOffset PublishedAt);

public sealed record NurseryPlaceReviews(
    decimal? Rating,
    int ReviewCount,
    string? GoogleMapsUri,
    IReadOnlyList<NurseryPlaceReview> Reviews);
