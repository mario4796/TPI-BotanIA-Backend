namespace BotanIA.Application.Climate.Interfaces;

public interface IWeatherService
{
    Task<WeatherDto> GetByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);
}

