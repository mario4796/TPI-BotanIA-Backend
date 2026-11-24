using BotanIA.Domain.Entities;

namespace BotanIA.Application.Nurseries;

public interface INurseryRepository
{
    Task<Nursery?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Nursery>> UpsertAsync(
        IReadOnlyList<NurseryPlace> places,
        CancellationToken cancellationToken = default);
}