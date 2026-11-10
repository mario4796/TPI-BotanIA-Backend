namespace BotanIA.Application.Plants.DTOs;

public sealed record SpeciesSuggestionDto(
    string CommonName,
    string ScientificName,
    long? TaxonId);
