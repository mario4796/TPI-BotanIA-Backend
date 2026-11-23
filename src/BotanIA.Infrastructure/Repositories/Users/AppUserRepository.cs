using BotanIA.Application.Admin;
using BotanIA.Application.Users;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Data;

namespace BotanIA.Infrastructure.Repositories.Users;

public sealed class AppUserRepository : IAppUserRepository
{
    private readonly BotanIADbContext _db;

    public AppUserRepository(BotanIADbContext db) => _db = db;

    public Task<AppUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Users.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, AppUser>> GetByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<Guid, AppUser>();
        }

        return await _db.Users
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
    }

    public Task<AppUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _db.Users.FirstOrDefaultAsync(x => x.Email.ToLower() == normalized, cancellationToken);
    }

    public Task<AppUser?> GetByTelegramChatIdAsync(long telegramChatId, CancellationToken cancellationToken = default)
        => _db.Users.FirstOrDefaultAsync(x => x.TelegramChatId == telegramChatId, cancellationToken);

    public Task<AppUser?> GetByTelegramLinkCodeAsync(string code, CancellationToken cancellationToken = default)
        => _db.Users.FirstOrDefaultAsync(x => x.TelegramLinkCode == code, cancellationToken);

    public Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return _db.Users.AnyAsync(x => x.Email.ToLower() == normalized, cancellationToken);
    }

    public Task<bool> IsEnabledAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Users
            .AsNoTracking()
            .AnyAsync(x => x.Id == id && x.DisabledAt == null, cancellationToken);

    public async Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _db.Users
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<AdminAccountStatusResult> SetEnabledAsync(
        Guid userId,
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var user = await _db.Users.SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
            if (user is null)
            {
                return AdminAccountStatusResult.NotFound;
            }

            if (enabled == (user.DisabledAt is null))
            {
                await transaction.CommitAsync(cancellationToken);
                return AdminAccountStatusResult.Updated;
            }

            if (!enabled && string.Equals(user.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                var enabledAdminCount = await _db.Users.CountAsync(
                    x => x.Role.ToLower() == "admin" && x.DisabledAt == null,
                    cancellationToken);
                if (enabledAdminCount <= 1)
                {
                    return AdminAccountStatusResult.CannotDisableLastAdmin;
                }
            }

            user.DisabledAt = enabled ? null : DateTimeOffset.UtcNow;
            user.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return AdminAccountStatusResult.Updated;
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            return AdminAccountStatusResult.ConcurrentUpdate;
        }
    }

    public async Task AddAsync(AppUser user, CancellationToken cancellationToken = default)
        => await _db.Users.AddAsync(user, cancellationToken);

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
        => await _db.SaveChangesAsync(cancellationToken);
}
