namespace BotanIA.Application.Plants.DTOs;

public enum PlantTimelinePdfFilter
{
    All,
    Care,
    Critical,
    Photos
}

public enum PlantTimelinePdfExportStatus
{
    Success,
    NotFound,
    UnsupportedLifecycle,
    InvalidFilter
}

public sealed record PlantTimelinePdfExportResult(
    PlantTimelinePdfExportStatus Status,
    byte[]? Content = null,
    string? FileName = null,
    string? ErrorDetail = null);

public sealed record PlantTimelinePdfDocument(
    string PlantName,
    string ScientificName,
    string Location,
    string? CurrentStatus,
    byte[]? ProfilePhotoBytes,
    string FilterCode,
    string FilterLabel,
    DateTimeOffset GeneratedAtLocal,
    int TotalCount,
    int AssessmentCount,
    int CareAndTaskCount,
    int ObservationCount,
    IReadOnlyList<PlantTimelinePdfMilestone> Milestones);

public sealed record PlantTimelinePdfMilestone(
    Guid Id,
    DateTimeOffset OccurredAtLocal,
    string EntryType,
    string Status,
    string Title,
    string Source,
    string? ActionBadge,
    string? ExtraBadge,
    string Description,
    PlantTimelineProtocolDto? Protocol,
    byte[]? PhotoBytes,
    string? PhotoCaption,
    PlantTimelineTelemetryDto? Telemetry,
    IReadOnlyList<PlantTimelinePdfObservation> Observations,
    string? ContextualSummary,
    IReadOnlyList<string>? ContextualRecommendations,
    string? FeedbackSummary);

public sealed record PlantTimelinePdfObservation(
    string Author,
    DateTimeOffset CreatedAtLocal,
    string Text);

public static class PlantTimelinePdfFilterParser
{
    public static bool TryParse(string? raw, out PlantTimelinePdfFilter filter)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            filter = PlantTimelinePdfFilter.All;
            return true;
        }

        switch (raw.Trim().ToLowerInvariant())
        {
            case "all":
                filter = PlantTimelinePdfFilter.All;
                return true;
            case "care":
                filter = PlantTimelinePdfFilter.Care;
                return true;
            case "critical":
                filter = PlantTimelinePdfFilter.Critical;
                return true;
            case "photos":
                filter = PlantTimelinePdfFilter.Photos;
                return true;
            default:
                filter = PlantTimelinePdfFilter.All;
                return false;
        }
    }

    public static string Code(PlantTimelinePdfFilter filter) => filter switch
    {
        PlantTimelinePdfFilter.Care => "care",
        PlantTimelinePdfFilter.Critical => "critical",
        PlantTimelinePdfFilter.Photos => "photos",
        _ => "all"
    };

    public static string Label(PlantTimelinePdfFilter filter) => filter switch
    {
        PlantTimelinePdfFilter.Care => "Cuidados",
        PlantTimelinePdfFilter.Critical => "Alertas críticas",
        PlantTimelinePdfFilter.Photos => "Fotos",
        _ => "Todos"
    };
}
