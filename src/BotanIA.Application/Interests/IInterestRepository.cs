using BotanIA.Domain.Entities;

namespace BotanIA.Application.Interests;

public interface IInterestRepository
{
    Task<IReadOnlyList<InterestItem>> GetAllByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<InterestItem?> GetByIdAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        Guid userId,
        string commonName,
        string? scientificName,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        InterestItem item,
        CancellationToken cancellationToken = default);

    void Remove(InterestItem item);
}
