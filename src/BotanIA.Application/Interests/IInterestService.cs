namespace BotanIA.Application.Interests;

public interface IInterestService
{
    Task<IReadOnlyList<InterestItemDto>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<InterestItemDto?> GetByIdAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<InterestItemDto> CreateAsync(
        CreateInterestCommand command,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default);
}
