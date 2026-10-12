using BotanIA.Application.Plants;

namespace BotanIA.Application.Climate;

public sealed class PlantClimateImpactService : IPlantClimateImpactService
{
    private readonly IPlantRepository _plants;
    private readonly IWeatherService _weather;

    // MVP2: perfiles mínimos tipados para validar el flujo completo.
    // TODO: mover estos umbrales a perfiles climáticos persistidos por especie.
    private static readonly IReadOnlyDictionary<string, ClimateProfile> Profiles =
        new Dictionary<string, ClimateProfile>(StringComparer.OrdinalIgnoreCase)
        {
            ["Ocimum basilicum"] = new(10m, 30m),
            ["Monstera deliciosa"] = new(12m, 30m),
            ["Dracaena trifasciata"] = new(8m, 32m)
        };

    private static readonly ClimateProfile DefaultProfile = new(5m, 35m);

    public PlantClimateImpactService(IPlantRepository plants, IWeatherService weather)
    {
        _plants = plants;
        _weather = weather;
    }

    public async Task<IReadOnlyList<PlantClimateImpactDto>> GetByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        var weather = await _weather.GetByLocationIdAsync(locationId, cancellationToken);
        var plants = await _plants.GetClimateCandidatesByLocationIdAsync(locationId, cancellationToken);
        if (plants.Count == 0)
        {
            return [];
        }

        var conditions = BuildConditions(weather);

        return plants
            .Select(plant => Evaluate(plant, conditions))
            .OrderByDescending(result => result.Severity)
            .ThenByDescending(result => result.Score)
            .ThenBy(result => result.Dto.PlantName)
            .Select(result => result.Dto)
            .ToArray();
    }

    private static EvaluationResult Evaluate(
        PlantClimateCandidateDto plant,
        ClimateConditions conditions)
    {
        var exposure = plant.Environment?.ToLowerInvariant() switch
        {
            "outdoor" => Exposure.Outdoor,
            "covered" => Exposure.Covered,
            _ => Exposure.Indoor
        };
        var profile = plant.SpeciesScientificName is not null
            && Profiles.TryGetValue(plant.SpeciesScientificName, out var configuredProfile)
                ? configuredProfile
                : DefaultProfile;

        if (conditions.HasThunderstorm && exposure is not Exposure.Indoor)
        {
            var critical = exposure is Exposure.Outdoor;
            return Result(
                plant,
                critical ? "urgent" : "attention",
                critical ? 3 : 2,
                100,
                "Protegela de la tormenta",
                "Hay tormentas previstas y la planta está expuesta al exterior.",
                "Asegurá la maceta y llevala a un lugar protegido si podés hacerlo con seguridad.");
        }

        if (conditions.MaximumWindSpeedKmh >= 35 && exposure is not Exposure.Indoor)
        {
            return Result(
                plant,
                "attention",
                2,
                (int)conditions.MaximumWindSpeedKmh,
                "Resguardala del viento",
                $"Se esperan vientos de hasta {conditions.MaximumWindSpeedKmh:0} km/h y la planta está expuesta.",
                "Revisá la estabilidad de la maceta y protegé los tallos frágiles.");
        }

        if (conditions.MinimumTemperatureCelsius < profile.MinimumTemperatureCelsius)
        {
            var difference = profile.MinimumTemperatureCelsius - conditions.MinimumTemperatureCelsius;
            var critical = difference >= 5 && exposure is not Exposure.Indoor;
            return Result(
                plant,
                critical ? "urgent" : "attention",
                critical ? 3 : 2,
                50 + (int)Math.Ceiling(difference),
                "Protegela del frío",
                $"La mínima prevista es {conditions.MinimumTemperatureCelsius:0} °C y el umbral inicial para esta especie es {profile.MinimumTemperatureCelsius:0} °C.",
                exposure is Exposure.Indoor
                    ? "Alejala de corrientes de aire y vidrios fríos."
                    : "Movela temporalmente a un sector más protegido.");
        }

        if (conditions.MaximumTemperatureCelsius > profile.MaximumTemperatureCelsius)
        {
            var difference = conditions.MaximumTemperatureCelsius - profile.MaximumTemperatureCelsius;
            var critical = difference >= 5 && exposure is Exposure.Outdoor;
            return Result(
                plant,
                critical ? "urgent" : "attention",
                critical ? 3 : 2,
                50 + (int)Math.Ceiling(difference),
                "Protegela del calor intenso",
                $"La máxima prevista es {conditions.MaximumTemperatureCelsius:0} °C y supera el umbral inicial de {profile.MaximumTemperatureCelsius:0} °C.",
                "Evitá el sol fuerte del mediodía y comprobá el sustrato en las horas más frescas.");
        }

        if (conditions.HasRain && exposure is Exposure.Outdoor)
        {
            return Result(
                plant,
                "attention",
                2,
                conditions.MaximumRainProbabilityPercent,
                "Evitá el exceso de agua",
                "Hay lluvia actual o prevista y la planta está al exterior.",
                "Posponé el riego y revisá que la maceta pueda drenar correctamente.");
        }

        if (conditions.HasRain && exposure is Exposure.Covered)
        {
            return Result(
                plant,
                "informational",
                1,
                conditions.MaximumRainProbabilityPercent,
                "Revisá si recibió lluvia",
                "La planta está semicubierta y podría recibir parte de la precipitación prevista.",
                "Comprobá el sustrato antes de decidir el próximo riego.");
        }

        return Result(
            plant,
            "informational",
            1,
            0,
            "Sin cambios por el clima",
            "No se detectaron condiciones externas que requieran un ajuste general.",
            "Mantené los cuidados habituales y revisá el sustrato antes de regar.");
    }

    private static ClimateConditions BuildConditions(WeatherDto weather)
    {
        var upcoming = weather.HourlyForecast.Take(8).ToArray();
        var conditionCodes = upcoming
            .Select(period => period.ConditionCode)
            .Prepend(weather.Current.ConditionCode)
            .ToArray();

        return new ClimateConditions(
            Math.Min(
                weather.Current.TemperatureCelsius,
                upcoming.Select(period => period.TemperatureCelsius).DefaultIfEmpty(weather.Current.TemperatureCelsius).Min()),
            Math.Max(
                weather.Current.TemperatureCelsius,
                upcoming.Select(period => period.TemperatureCelsius).DefaultIfEmpty(weather.Current.TemperatureCelsius).Max()),
            Math.Max(
                weather.Current.WindSpeedKmh,
                upcoming.Select(period => period.WindSpeedKmh).DefaultIfEmpty(weather.Current.WindSpeedKmh).Max()),
            upcoming.Select(period => period.RainProbabilityPercent).DefaultIfEmpty(0).Max(),
            conditionCodes.Any(code => code is >= 200 and < 300),
            (weather.Current.RainLastHourMm ?? 0) > 0
                || conditionCodes.Any(code => code is >= 300 and < 600)
                || upcoming.Any(period => period.RainProbabilityPercent >= 70));
    }

    private static EvaluationResult Result(
        PlantClimateCandidateDto plant,
        string priority,
        int severity,
        int score,
        string title,
        string reason,
        string action) =>
        new(
            new PlantClimateImpactDto(
                plant.PlantId,
                plant.PlantName,
                plant.SpeciesCommonName,
                plant.SpeciesScientificName,
                plant.LocationName,
                plant.Environment,
                priority,
                title,
                reason,
                action),
            severity,
            score);

    private sealed record ClimateProfile(
        decimal MinimumTemperatureCelsius,
        decimal MaximumTemperatureCelsius);

    private sealed record ClimateConditions(
        decimal MinimumTemperatureCelsius,
        decimal MaximumTemperatureCelsius,
        decimal MaximumWindSpeedKmh,
        int MaximumRainProbabilityPercent,
        bool HasThunderstorm,
        bool HasRain);

    private sealed record EvaluationResult(PlantClimateImpactDto Dto, int Severity, int Score);

    private enum Exposure
    {
        Indoor,
        Covered,
        Outdoor
    }
}
