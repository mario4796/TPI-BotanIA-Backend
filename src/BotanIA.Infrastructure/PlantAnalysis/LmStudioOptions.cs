namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class LmStudioOptions
{
    public const string LocalClientName = "LmStudioLocal";

    public string BaseUrl { get; set; } = "http://localhost:1234/v1/";

    public string LocalBaseUrl { get; set; } = "http://localhost:1234/v1/";

    public string ApiToken { get; set; } = string.Empty;

    public string PrimaryModelId { get; set; } = "google/gemma-4-26b-a4b-qat";

    public string FallbackModelId { get; set; } = "google/gemma-4-e4b";

    public int TimeoutSeconds { get; set; } = 180;
}
