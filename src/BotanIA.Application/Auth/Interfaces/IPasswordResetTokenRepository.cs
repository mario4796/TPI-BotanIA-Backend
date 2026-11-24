using BotanIA.Domain.Entities;

namespace BotanIA.Application.Auth.Interfaces;

public interface IPasswordResetTokenRepository
{
    Task AddAsync(PasswordResetToken token, CancellationToken cancellationToken = default);
    Task<PasswordResetToken?> GetByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<int> CountRecentForUserAsync(Guid userId, DateTimeOffset sinceUtc, CancellationToken cancellationToken = default);
    Task InvalidateActiveForUserAsync(Guid userId, DateTimeOffset invalidatedAt, CancellationToken cancellationToken = default);
}
