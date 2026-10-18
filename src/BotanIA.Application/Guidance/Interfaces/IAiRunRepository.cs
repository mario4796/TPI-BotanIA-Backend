using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IAiRunRepository // una corrida de IA produce una evaluación y esa evaluación produce una recomendación.
{
    Task<AiRun?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(AiRun run, CancellationToken cancellationToken = default);
}