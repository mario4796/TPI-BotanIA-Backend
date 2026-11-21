using BotanIA.Application.Guidance.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IEvaluationFeedbackRepository
{
    Task<AuthorizedEvaluationTarget?> GetAuthorizedEvaluationAsync(
        Guid evaluationId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> PlantBelongsToLocationAsync(
        Guid plantId,
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<EvaluationFeedback?> GetAsync(
        Guid evaluationId,
        Guid authorUserId,
        Guid? plantId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EvaluationFeedback>> ListByEvaluationAsync(
        Guid evaluationId,
        Guid authorUserId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        EvaluationFeedback feedback,
        CancellationToken cancellationToken = default);

    void Remove(EvaluationFeedback feedback);
}
