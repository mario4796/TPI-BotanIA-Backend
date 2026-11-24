using BotanIA.Application.Nurseries;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Nurseries;

public sealed class NurseryRepository(BotanIADbContext db) : INurseryRepository
{
    public Task<Nursery?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        db.Nurseries
            .AsNoTracking()
            .FirstOrDefaultAsync(
                nursery => nursery.Id == id && nursery.ArchivedAt == null,
                cancellationToken);

    public async Task<IReadOnlyList<Nursery>> UpsertAsync(
        IReadOnlyList<NurseryPlace> places,
        CancellationToken cancellationToken = default)
    {
        if (places.Count == 0)
        {
            return [];
        }

        var placeIds = places.Select(place => place.PlaceId).ToArray();
        var existing = await db.Nurseries
            .Where(nursery => nursery.GooglePlaceId != null && placeIds.Contains(nursery.GooglePlaceId))
            .ToListAsync(cancellationToken);
        var byPlaceId = existing.ToDictionary(nursery => nursery.GooglePlaceId!, StringComparer.Ordinal);
        var saved = new List<Nursery>(places.Count);

        foreach (var place in places)
        {
            if (!byPlaceId.TryGetValue(place.PlaceId, out var nursery))
            {
                nursery = new Nursery { GooglePlaceId = place.PlaceId };
                db.Nurseries.Add(nursery);
                byPlaceId[place.PlaceId] = nursery;
            }

            Apply(nursery, place);
            saved.Add(nursery);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            saved = await UpdateExistingAsync(places, cancellationToken);
        }

        return saved;
    }

    private async Task<List<Nursery>> UpdateExistingAsync(
        IReadOnlyList<NurseryPlace> places,
        CancellationToken cancellationToken)
    {
        var placeIds = places.Select(place => place.PlaceId).ToArray();
        var existing = await db.Nurseries
            .Where(nursery => nursery.GooglePlaceId != null && placeIds.Contains(nursery.GooglePlaceId))
            .ToListAsync(cancellationToken);
        var byPlaceId = existing.ToDictionary(nursery => nursery.GooglePlaceId!, StringComparer.Ordinal);
        var saved = new List<Nursery>(places.Count);

        foreach (var place in places)
        {
            if (!byPlaceId.TryGetValue(place.PlaceId, out var nursery))
            {
                nursery = new Nursery { GooglePlaceId = place.PlaceId };
                db.Nurseries.Add(nursery);
            }

            Apply(nursery, place);
            saved.Add(nursery);
        }

        await db.SaveChangesAsync(cancellationToken);
        return saved;
    }

    private static void Apply(Nursery nursery, NurseryPlace place)
    {
        nursery.Name = place.Name;
        nursery.AddressLine = place.Address;
        nursery.Latitude = place.Latitude;
        nursery.Longitude = place.Longitude;
        nursery.HoursLabel = place.HoursLabel;
        nursery.Categories = place.Category;
        nursery.GooglePlaceId = place.PlaceId;
        nursery.ArchivedAt = null;
    }
}
