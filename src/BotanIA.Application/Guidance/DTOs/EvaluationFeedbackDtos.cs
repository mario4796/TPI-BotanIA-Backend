using System.Text.Json;

namespace BotanIA.Application.Guidance.DTOs;

public sealed record UpsertEvaluationFeedbackRequest(
    Guid? PlantId,
    string? Usefulness,
    string? ActionTaken,
    string? Observation);

public sealed record EvaluationFeedbackDto(
    Guid Id,
    Guid EvaluationId,
    Guid LocationId,
    Guid? PlantId,
    string? Usefulness,
    string? ActionTaken,
    string? Observation,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record EvaluationDetailDto(
    Guid EvaluationId,
    string Purpose,
    string Status,
    Guid? PlantId,
    Guid LocationId,
    DateTimeOffset RequestedAt,
    DateTimeOffset? CompletedAt,
    decimal? Confidence,
    string? PromptVersion,
    string? ContextVersion,
    JsonElement? Result,
    IReadOnlyList<EvaluationFeedbackDto> Feedbacks);

public sealed record AuthorizedEvaluationTarget(
    Guid EvaluationId,
    string Purpose,
    string Status,
    Guid LocationId,
    Guid? PlantId,
    DateTimeOffset RequestedAt,
    DateTimeOffset? CompletedAt,
    decimal? Confidence,
    string? PromptVersion,
    string? ContextVersion,
    JsonElement? Result,
    IReadOnlySet<Guid>? SnapshotPlantIds);

public enum EvaluationFeedbackStatus
{
    Success = 0,
    NotFound = 1,
    ValidationError = 2,
    Conflict = 3
}

public sealed record EvaluationFeedbackResult<T>(
    EvaluationFeedbackStatus Status,
    T? Value = default,
    string? ErrorTitle = null,
    string? ErrorDetail = null)
{
    public static EvaluationFeedbackResult<T> Ok(T value) =>
        new(EvaluationFeedbackStatus.Success, value);

    public static EvaluationFeedbackResult<T> NotFound(string title, string detail) =>
        new(EvaluationFeedbackStatus.NotFound, ErrorTitle: title, ErrorDetail: detail);

    public static EvaluationFeedbackResult<T> Invalid(string title, string detail) =>
        new(EvaluationFeedbackStatus.ValidationError, ErrorTitle: title, ErrorDetail: detail);

    public static EvaluationFeedbackResult<T> Conflict(string title, string detail) =>
        new(EvaluationFeedbackStatus.Conflict, ErrorTitle: title, ErrorDetail: detail);
}
