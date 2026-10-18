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
    bool EsHoy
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
    IReadOnlyList<CalendarioItemDto> Calendario
);

