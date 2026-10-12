namespace BotanIA.Application.Plants;

public record SeedSheetDataDto(
    Guid Id,
    string Nombre,
    string NombreCientifico,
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

