namespace BotanIA.Application.Climate;

public interface IWeatherProvider
{
    Task<WeatherProviderSnapshot> GetAsync(
        decimal latitude,
        decimal longitude,
        CancellationToken cancellationToken = default);
}
