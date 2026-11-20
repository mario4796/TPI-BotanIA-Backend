namespace BotanIA.Application.TravelMode.Interfaces;

public interface ITravelModeRepository
{
    Task CreateAsync(global::BotanIA.Domain.Entities.TravelMode travelMode, CancellationToken cancellationToken = default);

    Task<global::BotanIA.Domain.Entities.TravelMode?> GetByTokenAsync(string token, CancellationToken cancellationToken = default);

    Task<global::BotanIA.Domain.Entities.TravelMode?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IEnumerable<global::BotanIA.Domain.Entities.TravelMode>> GetActiveByLocationAsync(Guid locationId, CancellationToken cancellationToken = default);

    Task<bool> RevokeAsync(Guid id, CancellationToken cancellationToken = default);
}