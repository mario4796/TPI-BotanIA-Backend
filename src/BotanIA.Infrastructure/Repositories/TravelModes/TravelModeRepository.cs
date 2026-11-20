using BotanIA.Application.TravelMode.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories;

public class TravelModeRepository : ITravelModeRepository
{
    private readonly BotanIADbContext _context;

    public TravelModeRepository(BotanIADbContext context)
    {
        _context = context;
    }

    public async Task CreateAsync(TravelMode travelMode, CancellationToken cancellationToken = default)
    {
        _context.TravelModes.Add(travelMode);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<TravelMode?> GetByTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        return await _context.TravelModes
            .FirstOrDefaultAsync(t => t.Token == token, cancellationToken);
    }

    public async Task<TravelMode?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.TravelModes
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    public async Task<IEnumerable<TravelMode>> GetActiveByLocationAsync(Guid locationId, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;

        return await _context.TravelModes
            .Where(t => t.LocationId == locationId
                && t.RevokedAt == null
                && t.EndsAt > now)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> RevokeAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var travelMode = await _context.TravelModes
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (travelMode == null || travelMode.RevokedAt != null)
        {
            return false;
        }

        travelMode.RevokedAt = DateTimeOffset.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}