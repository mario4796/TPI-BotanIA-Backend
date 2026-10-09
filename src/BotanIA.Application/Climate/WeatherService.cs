using BotanIA.Application.Locations;

namespace BotanIA.Application.Climate;

public sealed class WeatherService : IWeatherService
{
    private readonly ILocationRepository _locations;
    private readonly IWeatherProvider _weatherProvider;

    public WeatherService(ILocationRepository locations, IWeatherProvider weatherProvider)
    {
        _locations = locations;
        _weatherProvider = weatherProvider;
    }

    public async Task<WeatherDto> GetByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        var location = await _locations.GetByIdAsync(locationId, cancellationToken);
        if (location is null)
        {
            throw new WeatherLocationNotFoundException(locationId);
        }

        if (location.Latitude is null || location.Longitude is null)
        {
            throw new WeatherLocationCoordinatesMissingException(locationId);
        }

        var snapshot = await _weatherProvider.GetAsync(
            location.Latitude.Value,
            location.Longitude.Value,
            cancellationToken);

        var daily = BuildDailyForecast(snapshot.Forecast, location.TimeZone);

        return new WeatherDto(
            new WeatherLocationDto(
                location.Id,
                location.Name,
                location.City,
                location.Province,
                location.CountryCode,
                location.Latitude.Value,
                location.Longitude.Value,
                location.TimeZone),
            snapshot.Current,
            snapshot.Forecast,
            daily,
            snapshot.FetchedAt,
            snapshot.Source);
    }

    private static IReadOnlyList<DailyWeatherDto> BuildDailyForecast(
        IReadOnlyList<ForecastPeriodDto> periods,
        string timeZoneId)
    {
        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            timeZone = TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            timeZone = TimeZoneInfo.Utc;
        }

        return periods
            .GroupBy(period => TimeZoneInfo.ConvertTime(period.ForecastAt, timeZone).Date)
            .OrderBy(group => group.Key)
            .Take(5)
            .Select(group =>
            {
                var representative = group
                    .OrderBy(period => Math.Abs(
                        (TimeZoneInfo.ConvertTime(period.ForecastAt, timeZone).TimeOfDay
                            - TimeSpan.FromHours(12)).TotalMinutes))
                    .First();

                return new DailyWeatherDto(
                    DateOnly.FromDateTime(group.Key),
                    group.Min(period => period.TemperatureCelsius),
                    group.Max(period => period.TemperatureCelsius),
                    group.Max(period => period.RainProbabilityPercent),
                    representative.ConditionCode,
                    representative.Condition,
                    representative.Description,
                    representative.Icon);
            })
            .ToArray();
    }
}

