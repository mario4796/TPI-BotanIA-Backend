namespace BotanIA.Application.Climate.DTOs;

public sealed record WeatherDto(
    WeatherLocationDto Location,
    CurrentWeatherDto Current,
    IReadOnlyList<ForecastPeriodDto> HourlyForecast,
    IReadOnlyList<DailyWeatherDto> DailyForecast,
    DateTimeOffset UpdatedAt,
    string Source);

public sealed record WeatherLocationDto(
    Guid Id,
    string Name,
    string? City,
    string? Province,
    string CountryCode,
    decimal Latitude,
    decimal Longitude,
    string TimeZone);

public sealed record CurrentWeatherDto(
    DateTimeOffset ObservedAt,
    decimal TemperatureCelsius,
    decimal FeelsLikeCelsius,
    int HumidityPercent,
    int PressureHpa,
    decimal WindSpeedKmh,
    int? WindDirectionDegrees,
    int CloudinessPercent,
    int? VisibilityMeters,
    decimal? RainLastHourMm,
    int ConditionCode,
    string Condition,
    string Description,
    string Icon);

public sealed record ForecastPeriodDto(
    DateTimeOffset ForecastAt,
    decimal TemperatureCelsius,
    decimal FeelsLikeCelsius,
    int HumidityPercent,
    int PressureHpa,
    decimal WindSpeedKmh,
    int? WindDirectionDegrees,
    int RainProbabilityPercent,
    decimal? RainVolumeMm,
    int ConditionCode,
    string Condition,
    string Description,
    string Icon);

public sealed record DailyWeatherDto(
    DateOnly Date,
    decimal MinimumTemperatureCelsius,
    decimal MaximumTemperatureCelsius,
    int RainProbabilityPercent,
    int ConditionCode,
    string Condition,
    string Description,
    string Icon);

public sealed record WeatherProviderSnapshot(
    CurrentWeatherDto Current,
    IReadOnlyList<ForecastPeriodDto> Forecast,
    DateTimeOffset FetchedAt,
    string Source);
