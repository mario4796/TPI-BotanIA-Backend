using BotanIA.Application.Guidance.DTOs;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IEvaluationFeedbackService
{
    Task<EvaluationFeedbackResult<EvaluationDetailDto>> GetEvaluationAsync(
        Guid evaluationId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<EvaluationFeedbackResult<EvaluationFeedbackDto>> GetFeedbackAsync(
        Guid evaluationId,
        Guid userId,
        Guid? plantId,
        CancellationToken cancellationToken = default);

    Task<EvaluationFeedbackResult<EvaluationFeedbackDto>> UpsertFeedbackAsync(
        Guid evaluationId,
        Guid userId,
        UpsertEvaluationFeedbackRequest request,
        CancellationToken cancellationToken = default);

    Task<EvaluationFeedbackResult<bool>> DeleteFeedbackAsync(
        Guid evaluationId,
        Guid userId,
        Guid? plantId,
        CancellationToken cancellationToken = default);
}
