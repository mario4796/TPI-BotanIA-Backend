namespace BotanIA.Infrastructure.Nurseries;

public sealed class GooglePlacesOptions
{
    public const string SectionName = "GooglePlaces";

    public string BaseUrl { get; init; } = "https://places.googleapis.com";
    public string ApiKey { get; init; } = string.Empty;
    public int CacheMinutes { get; init; } = 60;
    public int TimeoutSeconds { get; init; } = 15;
    public string LanguageCode { get; init; } = "es";
    public string RegionCode { get; init; } = "AR";
    public string TextQuery { get; init; } = "vivero";
}
