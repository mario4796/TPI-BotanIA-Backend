namespace BotanIA.Application.ApiUsage;

public class ApiLimitsOptions
{
    public const string SectionName = "ApiLimits";
    public int OpenWeather { get; set; }
    public int PlantNet { get; set; }
    public int GooglePlaces { get; set; } = 50;
}