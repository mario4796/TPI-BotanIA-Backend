namespace BotanIA.Infrastructure.Climate;

public sealed class OpenWeatherOptions
{
    public const string SectionName = "OpenWeather";

    public string BaseUrl { get; init; } = "https://api.openweathermap.org";
    public string ApiKey { get; init; } = string.Empty;
    public int CacheMinutes { get; init; } = 10;
    public int TimeoutSeconds { get; init; } = 30;
}
