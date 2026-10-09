namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class LmStudioOptions
{
    public string BaseUrl { get; set; } = "http://localhost:1234/v1/";

    public string Model { get; set; } = "google/gemma-4-e4b";

    public int TimeoutSeconds { get; set; } = 180;
}
