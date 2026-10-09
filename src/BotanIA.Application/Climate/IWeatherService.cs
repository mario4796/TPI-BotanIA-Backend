namespace BotanIA.Application.Climate;

public interface IWeatherService
{
    Task<WeatherDto> GetByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);
}

