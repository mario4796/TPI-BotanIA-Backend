using BotanIA.Domain.Entities;
using BotanIA.Application.Admin;

namespace BotanIA.Application.Users.Interfaces;

public interface IAppUserRepository
{
    Task<AppUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, AppUser>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
    Task<AppUser?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<AppUser?> GetByTelegramChatIdAsync(long telegramChatId, CancellationToken cancellationToken = default);
    Task<AppUser?> GetByTelegramLinkCodeAsync(string code, CancellationToken cancellationToken = default);
    Task<bool> ExistsByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<bool> IsEnabledAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AppUser>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<AdminAccountStatusResult> SetEnabledAsync(
        Guid userId,
        bool enabled,
        CancellationToken cancellationToken = default);
    Task AddAsync(AppUser user, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}