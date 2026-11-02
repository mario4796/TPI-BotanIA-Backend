using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class INaturalistSpeciesResolver(
    HttpClient httpClient,
    IOptions<INaturalistOptions> options,
    ILogger<INaturalistSpeciesResolver> logger) : ISpeciesResolver
{
    private readonly INaturalistOptions _options = options.Value;

    public async Task<IReadOnlyList<SpeciesSuggestionDto>> SearchAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        var normalizedQuery = NormalizeQuery(query);
        if (normalizedQuery.Length < 2)
        {
            return [];
        }

        var requestUri =
            $"v1/taxa?q={Uri.EscapeDataString(normalizedQuery)}&rank=species&per_page=10&locale=es";
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.UserAgent.ParseAdd("BotanIA/1.0 (plant species lookup)");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "iNaturalist respondió HTTP {StatusCode} al buscar la especie {Query}.",
                (int)response.StatusCode,
                normalizedQuery);
            throw new HttpRequestException(
                $"iNaturalist respondió HTTP {(int)response.StatusCode}.",
                null,
                response.StatusCode);
        }

        var payload = await response.Content.ReadFromJsonAsync<INaturalistResponse>(
            cancellationToken: cancellationToken);
        if (payload?.Results is null)
        {
            return [];
        }

        return payload.Results
            .Where(result =>
                result.IsActive
                && string.Equals(result.IconicTaxonName, "Plantae", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(result.Name))
            .Select(result => new SpeciesSuggestionDto(
                CommonName: FirstNonEmpty(result.PreferredCommonName, result.MatchedTerm, result.Name)!,
                ScientificName: result.Name!,
                TaxonId: result.Id))
            .DistinctBy(result => result.ScientificName, StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToArray();
    }

    private static string NormalizeQuery(string value)
    {
        var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        var query = string.Join(
            ' ',
            builder.ToString()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

        foreach (var prefix in new[] { "planta de ", "planta ", "especie de " })
        {
            if (query.StartsWith(prefix, StringComparison.Ordinal))
            {
                query = query[prefix.Length..].Trim();
                break;
            }
        }

        return query;
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    private sealed class INaturalistResponse
    {
        [JsonPropertyName("results")]
        public List<INaturalistTaxon> Results { get; set; } = [];
    }

    private sealed class INaturalistTaxon
    {
        [JsonPropertyName("id")]
        public long? Id { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("preferred_common_name")]
        public string? PreferredCommonName { get; set; }

        [JsonPropertyName("matched_term")]
        public string? MatchedTerm { get; set; }

        [JsonPropertyName("is_active")]
        public bool IsActive { get; set; } = true;

        [JsonPropertyName("iconic_taxon_name")]
        public string? IconicTaxonName { get; set; }
    }
}
