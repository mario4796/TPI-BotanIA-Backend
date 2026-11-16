namespace BotanIA.Application.Plants;

public sealed record PlantTimelineTransition(
    string HealthStatus,
    string ConditionLabel,
    string Summary,
    string? ProtocolTitle,
    string? ProtocolBody,
    string? Priority,
    string? ActionType);

public static class PlantTimelineRules
{
    public static string Band(string? status) => status switch
    {
        "critical" or "worsening" => "critical",
        "mild_stress" or "recovering" or "unknown" => "attention",
        _ => "healthy"
    };

    public static PlantTimelineTransition? Evaluate(
        string? previousStatus,
        decimal soil,
        decimal? light,
        decimal? temperature)
    {
        var proposed = Classify(soil, light, temperature);
        if (previousStatus is null)
            return Band(proposed.HealthStatus) == "healthy" ? null : proposed;

        var previousBand = Band(previousStatus);
        var nextBand = Band(proposed.HealthStatus);
        if (previousBand == nextBand)
            return null;
        if (Rank(nextBand) < Rank(previousBand) && !CanRecover(previousBand, soil, light, temperature))
            return null;
        return proposed;
    }

    private static int Rank(string band) => band switch
    {
        "critical" => 2,
        "attention" => 1,
        _ => 0
    };

    private static bool CanRecover(string previousBand, decimal soil, decimal? light, decimal? temperature)
    {
        var temperatureOk = temperature is null || temperature is >= 12 and <= 30;
        if (previousBand == "critical")
            return soil >= 30 && (light is null || light <= 75) && temperatureOk;
        return soil is >= 40 and <= 80 && (light is null || light <= 85) && temperatureOk;
    }

    private static PlantTimelineTransition Classify(decimal soil, decimal? light, decimal? temperature)
    {
        if (soil < 15 || (soil < 25 && light > 80))
        {
            var dry = soil < 15;
            return new(
                "critical",
                dry ? "Sustrato seco" : "Exceso de sol",
                dry
                    ? "El sustrato está muy seco. Conviene rehidratar de a poco y alejar la planta del sol directo."
                    : "La humedad viene en descenso y la luz está muy alta. Conviene atenuar el sol y revisar el riego.",
                "Protocolo de recuperación",
                dry
                    ? "Regá de forma gradual, dejá escurrir el exceso y reubicá la planta en un sitio luminoso sin sol directo."
                    : "Alejá la planta del sol directo y comprobá la humedad del sustrato antes de volver a regar.",
                "urgent",
                "rescue");
        }

        if (soil < 35)
            return Attention(
                "Humedad descendente",
                "La humedad del sustrato descendió. Conviene revisar el riego antes de que la planta se estrese.",
                "Comprobá la humedad del sustrato antes de regar y volvé a medir después del cuidado.");
        if (soil > 90)
            return Attention(
                "Sustrato saturado",
                "El sustrato está saturado de agua. Conviene dejar de regar y mejorar el drenaje.",
                "Dejá de regar hasta que el sustrato pierda el exceso de agua y verificá que la maceta drene.");
        if (temperature > 34)
            return Attention(
                "Calor excesivo",
                "La temperatura ambiente está alta para la planta. Conviene bajar la exposición y revisar el agua.",
                "Alejala de fuentes de calor y del sol directo, y comprobá que el sustrato no se seque rápido.");
        if (temperature < 8)
            return Attention(
                "Frío",
                "La temperatura ambiente está baja. Conviene proteger la planta del frío.",
                "Llevala a un lugar más templado y evitá el riego con el sustrato frío.");

        return new(
            "healthy",
            "Estable",
            "La humedad, la luz y la temperatura volvieron a un rango estable.",
            null, null, null, null);
    }

    private static PlantTimelineTransition Attention(string label, string summary, string protocol) =>
        new("mild_stress", label, summary, "Alerta preventiva", protocol, "attention", "preventive");
}