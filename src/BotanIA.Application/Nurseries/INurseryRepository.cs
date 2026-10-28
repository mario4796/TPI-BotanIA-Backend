using BotanIA.Domain.Entities;

namespace BotanIA.Application.Nurseries;

public interface INurseryRepository
{
    Task<IReadOnlyList<Nursery>> ListActiveAsync(CancellationToken cancellationToken = default);
    Task<Nursery?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default);
}