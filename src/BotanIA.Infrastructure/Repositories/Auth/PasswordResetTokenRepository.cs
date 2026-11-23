using BotanIA.Application.Auth.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Auth;

public sealed class PasswordResetTokenRepository(BotanIADbContext db) : IPasswordResetTokenRepository
{
    public async Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken = default)
        => await db.PasswordResetTokens.AddAsync(token, cancellationToken);

    public Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
        => db.PasswordResetTokens.FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);

    public Task<int> CountRecentForUserAsync(Guid userId, DateTimeOffset sinceUtc, CancellationToken cancellationToken = default)
        => db.PasswordResetTokens.CountAsync(
            x => x.UserId == userId && x.CreatedAt >= sinceUtc,
            cancellationToken);

    public async Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset invalidatedAt, CancellationToken cancellationToken = default)
    {
        var active = await db.PasswordResetTokens
            .Where(x => x.UserId == userId && x.UsedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in active)
        {
            token.UsedAt = invalidatedAt;
        }
    }
}
