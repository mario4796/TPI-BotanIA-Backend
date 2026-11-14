using System.Text.Json.Serialization;

namespace BotanIA.Application.Plants.DTOs;

public sealed record PlantIdentificationResult
{
    [JsonPropertyName("planta")]
    public string? Planta { get; init; }

    [JsonPropertyName("confianza")]
    public string Confianza { get; init; } = "baja";

    [JsonPropertyName("advertencias")]
    public string[] Advertencias { get; init; } = [];

    [JsonPropertyName("habito")]
    public string? Habito { get; init; }

    [JsonPropertyName("diagnosticoVisual")]
    public string? DiagnosticoVisual { get; init; }

    [JsonPropertyName("fichaPlanta")]
    public PlantCareSheet? FichaPlanta { get; init; }
}

public sealed record PlantCareSheet
{
    [JsonPropertyName("nombreCientifico")]
    public string? NombreCientifico { get; init; }

    [JsonPropertyName("tipoPlanta")]
    public string? TipoPlanta { get; init; }

    [JsonPropertyName("demandaAgua")]
    public string DemandaAgua { get; init; } = "desconocida";

    [JsonPropertyName("luzRecomendada")]
    public string? LuzRecomendada { get; init; }

    [JsonPropertyName("humedadSueloRecomendada")]
    public string? HumedadSueloRecomendada { get; init; }

    [JsonPropertyName("temperaturaAmbienteRecomendada")]
    public string? TemperaturaAmbienteRecomendada { get; init; }

    [JsonPropertyName("humedadAmbienteRecomendada")]
    public string? HumedadAmbienteRecomendada { get; init; }

    [JsonPropertyName("sustratoRecomendado")]
    public string? SustratoRecomendado { get; init; }

    [JsonPropertyName("criterioRiego")]
    public string? CriterioRiego { get; init; }

    [JsonPropertyName("intervaloRiegoBaseHoras")]
    public int? IntervaloRiegoBaseHoras { get; init; }
}
