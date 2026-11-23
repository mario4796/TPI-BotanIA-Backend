namespace BotanIA.Application.Plants.DTOs;

public record SensorInfoDto(
    bool Conectado,
    string? IdUnidad = null
);

public record CuidadosRecomendadosDto(
    string? Luz,
    string? HumedadSuelo,
    string? TemperaturaAmbiente,
    string? HumedadAmbiente
);

public record RecomendacionItemDto(
    string Title,
    string Description
);

public record CalendarioItemDto(
    Guid Id,
    string Dia,
    string Tarea,
    string ColorTexto,
    bool EsHoy,
    string ActionType,
    string Status,
    DateTimeOffset? DueAt,
    bool HasCareNote = false
);
public record SeedlingDevelopmentDto(
    bool CotyledonsUnfolded,
    bool TrueLeavesAppeared,
    bool StemHardened,
    int? DaysUntilAcclimationComplete,
    DateTimeOffset? TransplantedAt
);
public record PlantSheetDataDto(
    Guid Id,
    string Nombre,
    string NombreCientifico,
    string ImageUrl,
    string Etiquetas,
    string Descripcion,
    SensorInfoDto Sensor,
    string Estado,
    CuidadosRecomendadosDto CuidadosRecomendados,
    string ProximaFertilizacion,
    IReadOnlyList<RecomendacionItemDto> Recomendaciones,
    IReadOnlyList<CalendarioItemDto> Calendario,
    SeedlingDevelopmentDto? DesarrolloSeedling
);


