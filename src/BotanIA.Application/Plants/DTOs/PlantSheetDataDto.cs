namespace BotanIA.Application.Plants.DTOs;

public record SensorInfoDto(
    bool Conectado,
    string? IdUnidad = null
);

public record LuzInfoDto(
    string Tipo,
    string Detalle,
    int Porcentaje
);

public record HumedadInfoDto(
    decimal? Actual,
    string RangoOptimo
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
    DateTimeOffset? DueAt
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
    LuzInfoDto Luz,
    HumedadInfoDto Humedad,
    string ProximaFertilizacion,
    IReadOnlyList<RecomendacionItemDto> Recomendaciones,
    IReadOnlyList<CalendarioItemDto> Calendario,
    SeedlingDevelopmentDto? DesarrolloSeedling
);


