using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Nurseries;

public sealed class NurseriesService(
    ILocationRepository locations,
    INurseryRepository nurseries,
    INurseryPlacesProvider places) : INurseriesService
{
    public const double RadiusKm = 10;
    public const int RadiusMeters = 10_000;

    public async Task<NearbyNurseriesDto> GetNearbyAsync(
        Guid userId,
        Guid? locationId,
        CancellationToken cancellationToken = default)
    {
        var origin = await ResolveOriginAsync(userId, locationId, cancellationToken);
        var found = await places.SearchAsync(origin.Latitude, origin.Longitude, RadiusMeters, cancellationToken);

        var nearest = found
            .Select(place => (Place: place, Kilometers: DistanceKm(origin.Latitude, origin.Longitude, place.Latitude, place.Longitude)))
            .Where(item => item.Kilometers <= RadiusKm)
            .OrderBy(item => item.Kilometers)
            .ThenBy(item => item.Place.Name, StringComparer.Ordinal)
            .ToArray();

        var saved = await nurseries.UpsertAsync(nearest.Select(item => item.Place).ToArray(), cancellationToken);
        var byPlaceId = saved.ToDictionary(nursery => nursery.GooglePlaceId!, StringComparer.Ordinal);

        var summaries = nearest
            .Select((item, index) => ToSummary(byPlaceId[item.Place.PlaceId], item.Place, item.Kilometers, index == 0))
            .ToArray();

        return new NearbyNurseriesDto(
            new NurseryOriginDto(origin.Id, origin.Name, origin.City, origin.Latitude, origin.Longitude),
            RadiusKm,
            summaries);
    }

    public async Task<NurseryReviewsDto> GetReviewsAsync(
        Guid nurseryId,
        CancellationToken cancellationToken = default)
    {
        var nursery = await nurseries.GetActiveByIdAsync(nurseryId, cancellationToken)
            ?? throw new NurseryNotFoundException(nurseryId);

        if (string.IsNullOrWhiteSpace(nursery.GooglePlaceId))
        {
            throw new NurseryNotFoundException(nurseryId);
        }

        var details = await places.GetReviewsAsync(nursery.GooglePlaceId, cancellationToken);
        var reviews = details.Reviews
            .OrderByDescending(review => review.PublishedAt)
            .Select(review => new NurseryReviewDto(
                StableId(review.SourceId),
                review.AuthorName,
                review.Rating,
                review.Comment,
                review.PublishedAt,
                review.AuthorUri))
            .ToArray();

        return new NurseryReviewsDto(
            nursery.Id,
            nursery.Name,
            details.Rating,
            details.ReviewCount,
            reviews,
            details.GoogleMapsUri);
    }

    private async Task<Location> ResolveOriginAsync(
        Guid userId,
        Guid? locationId,
        CancellationToken cancellationToken)
    {
        if (locationId is Guid requestedId)
        {
            return await locations.GetByIdAndOwnerAsync(requestedId, userId, cancellationToken)
                ?? throw new NurseryOriginNotFoundException(requestedId);
        }

        return await locations.GetDefaultByOwnerAsync(userId, cancellationToken)
            ?? throw new NurseryLocationMissingException(userId);
    }

    private static NurserySummaryDto ToSummary(Nursery nursery, NurseryPlace place, double kilometers, bool isNearest) =>
        new(
            nursery.Id,
            nursery.Name,
            nursery.AddressLine,
            nursery.Latitude,
            nursery.Longitude,
            Math.Round(kilometers, 1, MidpointRounding.AwayFromZero),
            nursery.HoursLabel,
            SplitCategories(nursery.Categories),
            place.Rating,
            place.ReviewCount,
            isNearest,
            nursery.GooglePlaceId,
            place.GoogleMapsUri);

    private static string[] SplitCategories(string categories) =>
        categories.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal static double DistanceKm(decimal originLatitude, decimal originLongitude, decimal latitude, decimal longitude)
    {
        const double earthRadiusKm = 6371d;
        var latitudeDelta = ToRadians((double)(latitude - originLatitude));
        var longitudeDelta = ToRadians((double)(longitude - originLongitude));
        var originLat = ToRadians((double)originLatitude);
        var placeLat = ToRadians((double)latitude);

        var haversine = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2)
            + Math.Cos(originLat) * Math.Cos(placeLat)
            * Math.Sin(longitudeDelta / 2) * Math.Sin(longitudeDelta / 2);

        return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(haversine), Math.Sqrt(1 - haversine));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180d;

    private static Guid StableId(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return new Guid(hash.AsSpan(0, 16));
    }
}
