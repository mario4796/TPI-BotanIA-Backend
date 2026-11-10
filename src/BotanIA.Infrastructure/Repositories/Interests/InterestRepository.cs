using BotanIA.Application.Interests;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Interests;

public sealed class InterestRepository(BotanIADbContext db) : IInterestRepository
{
    public async Task<IReadOnlyList<InterestItem>> GetAllByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await db.Set<InterestItem>()
            .Where(item => item.OwnerUserId == userId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public Task<InterestItem?> GetByIdAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.Set<InterestItem>().FirstOrDefaultAsync(
            item => item.Id == id && item.OwnerUserId == userId,
            cancellationToken);

    public Task<bool> ExistsAsync(
        Guid userId,
        string commonName,
        string? scientificName,
        CancellationToken cancellationToken = default)
    {
        var normalizedScientificName = scientificName ?? string.Empty;
        return db.Set<InterestItem>().AnyAsync(
            item => item.OwnerUserId == userId
                && item.CommonName.ToLower() == commonName.ToLower()
                && (item.ScientificName ?? string.Empty).ToLower() == normalizedScientificName.ToLower(),
            cancellationToken);
    }

    public async Task AddAsync(
        InterestItem item,
        CancellationToken cancellationToken = default)
    {
        await db.Set<InterestItem>().AddAsync(item, cancellationToken);
    }

    public void Remove(InterestItem item) => db.Set<InterestItem>().Remove(item);
}
