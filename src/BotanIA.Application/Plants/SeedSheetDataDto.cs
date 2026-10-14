using System.Text.Json.Serialization;

namespace BotanIA.Application.Plants;

public record SeedSheetDataDto(
    Guid Id,
    string Nombre,
    string NombreCientifico,
    [property: JsonPropertyName("imagenUrl")]
    string ImageUrl,
    string FechaSiembra,
    string Ubicacion,
    int DiasEstimadosGerminacion,
    bool RegadaHoy,
    string Notas,
    int Cantidad,
    string? Environment,
    string? PotType
);

