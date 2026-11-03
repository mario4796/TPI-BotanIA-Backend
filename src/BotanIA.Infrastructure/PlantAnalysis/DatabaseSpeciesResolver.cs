using System.Globalization;
using System.Text;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;

namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class DatabaseSpeciesResolver(ISpeciesRepository speciesRepository) : ISpeciesResolver
{
    private static readonly HashSet<string> IgnoredWords =
        ["de", "del", "la", "las", "el", "los", "planta", "especie"];

    public async Task<IReadOnlyList<SpeciesSuggestionDto>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = Normalize(query);
        var queryWords = normalizedQuery
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(word => !IgnoredWords.Contains(word))
            .ToArray();

        if (queryWords.Length == 0)
        {
            return [];
        }

        var species = await speciesRepository.GetCatalogAsync(cancellationToken);
        var match = species
            .Select(species => new
            {
                Species = species,
                CommonName = Normalize(species.CommonName)
            })
            .Where(item => queryWords.All(word => item.CommonName.Contains(word, StringComparison.Ordinal)))
            .OrderByDescending(item => item.CommonName == normalizedQuery)
            .ThenBy(item => item.CommonName.Length)
            .ThenBy(item => item.CommonName, StringComparer.Ordinal)
            .FirstOrDefault();

        return match is null
            ? []
            : [
                new SpeciesSuggestionDto(
                    match.Species.CommonName,
                    match.Species.ScientificName!,
                    null)
            ];
    }

    private static string Normalize(string value)
    {
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return string.Join(
            ' ',
            builder.ToString()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }
}
