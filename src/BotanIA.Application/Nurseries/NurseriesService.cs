using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Nurseries;

public sealed class NurseriesService(ILocationRepository locations, INurseryRepository nurseries) : INurseriesService
{
    public const double RadiusKm = 10;

    public async Task<NearbyNurseriesDto> GetNearbyAsync(
        Guid userId,
        Guid? locationId,
        CancellationToken cancellationToken = default)
    {
        var origin = await ResolveOriginAsync(userId, locationId, cancellationToken);
        var catalog = await nurseries.ListActiveAsync(cancellationToken);

        var nearest = catalog
            .Select(nursery => (Nursery: nursery, Kilometers: DistanceKm(origin, nursery)))
            .Where(item => item.Kilometers <= RadiusKm)
            .OrderBy(item => item.Kilometers)
            .ThenBy(item => item.Nursery.Name)
            .Select((item, index) => ToSummary(item.Nursery, item.Kilometers, index == 0))
            .ToArray();

        return new NearbyNurseriesDto(
            new NurseryOriginDto(origin.Id, origin.Name, origin.City, origin.Latitude, origin.Longitude),
            RadiusKm,
            nearest);
    }

    public async Task<NurseryReviewsDto> GetReviewsAsync(
        Guid nurseryId,
        CancellationToken cancellationToken = default)
    {
        var nursery = await nurseries.GetActiveByIdAsync(nurseryId, cancellationToken)
            ?? throw new NurseryNotFoundException(nurseryId);

        var reviews = nursery.Reviews
            .OrderByDescending(review => review.CreatedAt)
            .Select(review => new NurseryReviewDto(
                review.Id,
                review.AuthorName,
                review.Rating,
                review.Comment,
                review.CreatedAt))
            .ToArray();

        return new NurseryReviewsDto(
            nursery.Id,
            nursery.Name,
            AverageRating(nursery.Reviews),
            nursery.Reviews.Count,
            reviews);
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

    private static NurserySummaryDto ToSummary(Nursery nursery, double kilometers, bool isNearest) =>
        new(
            nursery.Id,
            nursery.Name,
            nursery.AddressLine,
            nursery.Latitude,
            nursery.Longitude,
            Math.Round(kilometers, 1, MidpointRounding.AwayFromZero),
            nursery.HoursLabel,
            SplitCategories(nursery.Categories),
            AverageRating(nursery.Reviews),
            nursery.Reviews.Count,
            isNearest);

    private static string[] SplitCategories(string categories) =>
        categories.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static decimal? AverageRating(IReadOnlyCollection<NurseryReview> reviews)
    {
        if (reviews.Count == 0)
        {
            return null;
        }

        var average = reviews.Average(review => (decimal)review.Rating);
        return Math.Round(average, 1, MidpointRounding.AwayFromZero);
    }

    internal static double DistanceKm(Location origin, Nursery nursery)
    {
        const double earthRadiusKm = 6371d;
        var latitudeDelta = ToRadians((double)(nursery.Latitude - origin.Latitude));
        var longitudeDelta = ToRadians((double)(nursery.Longitude - origin.Longitude));
        var originLatitude = ToRadians((double)origin.Latitude);
        var nurseryLatitude = ToRadians((double)nursery.Latitude);

        var haversine = Math.Sin(latitudeDelta / 2) * Math.Sin(latitudeDelta / 2)
            + Math.Cos(originLatitude) * Math.Cos(nurseryLatitude)
            * Math.Sin(longitudeDelta / 2) * Math.Sin(longitudeDelta / 2);

        return earthRadiusKm * 2 * Math.Atan2(Math.Sqrt(haversine), Math.Sqrt(1 - haversine));
    }

    private static double ToRadians(double degrees) => degrees * Math.PI / 180d;
}

