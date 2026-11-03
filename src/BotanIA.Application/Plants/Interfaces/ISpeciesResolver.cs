using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface ISpeciesResolver
{
    Task<IReadOnlyList<SpeciesSuggestionDto>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default);
}
