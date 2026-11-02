namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class INaturalistOptions
{
    public const string SectionName = "INaturalist";

    public string BaseUrl { get; set; } = "https://api.inaturalist.org/";

    public int TimeoutSeconds { get; set; } = 15;
}
