namespace BotanIA.Application.Climate.Interfaces;

public interface IWeatherProvider
{
    Task<WeatherProviderSnapshot> GetAsync(
        decimal latitude,
        decimal longitude,
        CancellationToken cancellationToken = default);
}
