using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Services;

public sealed class EvaluationFeedbackService(
    IEvaluationFeedbackRepository repository,
    IUnitOfWork unitOfWork) : IEvaluationFeedbackService
{
    private const int MaxObservationLength = 500;

    private static readonly HashSet<string> ValidUsefulness =
        ["useful", "partial", "not_useful", "unsure"];

    private static readonly HashSet<string> ValidActionTaken =
        ["all", "some", "none", "not_yet"];

    public async Task<EvaluationFeedbackResult<EvaluationDetailDto>> GetEvaluationAsync(
        Guid evaluationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var evaluation = await repository.GetAuthorizedEvaluationAsync(evaluationId, userId, cancellationToken);
        if (evaluation is null)
        {
            return EvaluationFeedbackResult<EvaluationDetailDto>.NotFound(
                "Evaluación no encontrada.",
                "No se encontró la evaluación solicitada para tu cuenta.");
        }

        var feedbacks = await repository.ListByEvaluationAsync(evaluationId, userId, cancellationToken);
        var detail = new EvaluationDetailDto(
            evaluation.EvaluationId,
            evaluation.Purpose,
            evaluation.Status,
            evaluation.PlantId,
            evaluation.LocationId,
            evaluation.RequestedAt,
            evaluation.CompletedAt,
            evaluation.Confidence,
            evaluation.PromptVersion,
            evaluation.ContextVersion,
            evaluation.Result,
            feedbacks.Select(ToDto).ToArray());

        return EvaluationFeedbackResult<EvaluationDetailDto>.Ok(detail);
    }

    public async Task<EvaluationFeedbackResult<EvaluationFeedbackDto>> GetFeedbackAsync(
        Guid evaluationId,
        Guid userId,
        Guid? plantId,
        CancellationToken cancellationToken = default)
    {
        var targetResolution = await ResolveTargetAsync(evaluationId, userId, plantId, cancellationToken);
        if (targetResolution.Status != EvaluationFeedbackStatus.Success)
        {
            return new EvaluationFeedbackResult<EvaluationFeedbackDto>(
                targetResolution.Status,
                ErrorTitle: targetResolution.ErrorTitle,
                ErrorDetail: targetResolution.ErrorDetail);
        }

        var feedback = await repository.GetAsync(
            evaluationId,
            userId,
            targetResolution.Value!.TargetPlantId,
            cancellationToken);
        if (feedback is null)
        {
            return EvaluationFeedbackResult<EvaluationFeedbackDto>.NotFound(
                "Feedback no encontrado.",
                "Todavía no registraste una valoración para esta evaluación.");
        }

        return EvaluationFeedbackResult<EvaluationFeedbackDto>.Ok(ToDto(feedback));
    }

    public async Task<EvaluationFeedbackResult<EvaluationFeedbackDto>> UpsertFeedbackAsync(
        Guid evaluationId,
        Guid userId,
        UpsertEvaluationFeedbackRequest request,
        CancellationToken cancellationToken = default)
    {
        var usefulness = NormalizeToken(request.Usefulness);
        if (usefulness is not null && !ValidUsefulness.Contains(usefulness))
        {
            return EvaluationFeedbackResult<EvaluationFeedbackDto>.Invalid(
                "Utilidad inválida.",
                "Elegí si la evaluación te resultó útil, parcialmente útil, no útil o si todavía no sabés.");
        }

        var actionTaken = NormalizeToken(request.ActionTaken);
        if (actionTaken is not null && !ValidActionTaken.Contains(actionTaken))
        {
            return EvaluationFeedbackResult<EvaluationFeedbackDto>.Invalid(
                "Acción declarada inválida.",
                "Indicá si seguiste todas las recomendaciones, algunas, ninguna o todavía no.");
        }

        var observation = string.IsNullOrWhiteSpace(request.Observation)
            ? null
            : request.Observation.Trim();
        if (observation is not null && observation.Length > MaxObservationLength)
        {
            return EvaluationFeedbackResult<EvaluationFeedbackDto>.Invalid(
                "La observación es demasiado larga.",
                $"La observación no puede superar los {MaxObservationLength} caracteres.");
        }

        if (usefulness is null && actionTaken is null && observation is null)
        {
            return EvaluationFeedbackResult<EvaluationFeedbackDto>.Invalid(
                "Falta información de feedback.",
                "Indicá al menos una valoración, una acción tomada o una observación.");
        }

        var targetResolution = await ResolveTargetAsync(
            evaluationId,
            userId,
            request.PlantId,
            cancellationToken);
        if (targetResolution.Status != EvaluationFeedbackStatus.Success)
        {
            return new EvaluationFeedbackResult<EvaluationFeedbackDto>(
                targetResolution.Status,
                ErrorTitle: targetResolution.ErrorTitle,
                ErrorDetail: targetResolution.ErrorDetail);
        }

        var target = targetResolution.Value!;
        var now = DateTimeOffset.UtcNow;
        var existing = await repository.GetAsync(
            evaluationId,
            userId,
            target.TargetPlantId,
            cancellationToken);

        if (existing is null)
        {
            var created = new EvaluationFeedback
            {
                EvaluationId = evaluationId,
                AuthorUserId = userId,
                LocationId = target.LocationId,
                PlantId = target.TargetPlantId,
                Usefulness = usefulness,
                ActionTaken = actionTaken,
                Observation = observation,
                CreatedAt = now,
                UpdatedAt = now
            };
            await repository.AddAsync(created, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return EvaluationFeedbackResult<EvaluationFeedbackDto>.Ok(ToDto(created));
        }

        existing.Usefulness = usefulness;
        existing.ActionTaken = actionTaken;
        existing.Observation = observation;
        existing.UpdatedAt = now;
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return EvaluationFeedbackResult<EvaluationFeedbackDto>.Ok(ToDto(existing));
    }

    public async Task<EvaluationFeedbackResult<bool>> DeleteFeedbackAsync(
        Guid evaluationId,
        Guid userId,
        Guid? plantId,
        CancellationToken cancellationToken = default)
    {
        var targetResolution = await ResolveTargetAsync(evaluationId, userId, plantId, cancellationToken);
        if (targetResolution.Status != EvaluationFeedbackStatus.Success)
        {
            return new EvaluationFeedbackResult<bool>(
                targetResolution.Status,
                ErrorTitle: targetResolution.ErrorTitle,
                ErrorDetail: targetResolution.ErrorDetail);
        }

        var existing = await repository.GetAsync(
            evaluationId,
            userId,
            targetResolution.Value!.TargetPlantId,
            cancellationToken);
        if (existing is not null)
        {
            repository.Remove(existing);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return EvaluationFeedbackResult<bool>.Ok(true);
    }

    private async Task<EvaluationFeedbackResult<ResolvedFeedbackTarget>> ResolveTargetAsync(
        Guid evaluationId,
        Guid userId,
        Guid? requestedPlantId,
        CancellationToken cancellationToken)
    {
        var evaluation = await repository.GetAuthorizedEvaluationAsync(evaluationId, userId, cancellationToken);
        if (evaluation is null)
        {
            return EvaluationFeedbackResult<ResolvedFeedbackTarget>.NotFound(
                "Evaluación no encontrada.",
                "No se encontró la evaluación solicitada para tu cuenta.");
        }

        if (!string.Equals(evaluation.Status, "completed", StringComparison.Ordinal))
        {
            return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Conflict(
                "Evaluación no completada.",
                "Solo podés enviar feedback sobre una evaluación completada.");
        }

        if (string.Equals(evaluation.Purpose, "follow_up", StringComparison.Ordinal))
        {
            if (evaluation.PlantId is not Guid evaluatedPlantId)
            {
                return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Conflict(
                    "Alcance de evaluación incompleto.",
                    "La evaluación no tiene una planta verificable asociada.");
            }

            if (requestedPlantId.HasValue && requestedPlantId.Value != evaluatedPlantId)
            {
                return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Invalid(
                    "Planta incompatible.",
                    "El identificador de planta no coincide con la planta evaluada.");
            }

            return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Ok(
                new ResolvedFeedbackTarget(evaluation.LocationId, evaluatedPlantId));
        }

        if (string.Equals(evaluation.Purpose, "garden_evaluation", StringComparison.Ordinal))
        {
            if (evaluation.SnapshotPlantIds is null)
            {
                return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Conflict(
                    "Alcance de evaluación incompleto.",
                    "Esta evaluación de jardín no tiene snapshot de contexto verificable.");
            }

            if (requestedPlantId is Guid targetPlantId)
            {
                var belongs = await repository.PlantBelongsToLocationAsync(
                    targetPlantId,
                    evaluation.LocationId,
                    userId,
                    cancellationToken);
                if (!belongs || !evaluation.SnapshotPlantIds.Contains(targetPlantId))
                {
                    return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Invalid(
                        "Planta fuera del alcance de la evaluación.",
                        "La planta indicada no pertenece al domicilio o no fue incluida en esa evaluación.");
                }
            }

            return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Ok(
                new ResolvedFeedbackTarget(evaluation.LocationId, requestedPlantId));
        }

        return EvaluationFeedbackResult<ResolvedFeedbackTarget>.Conflict(
            "Tipo de evaluación no compatible.",
            "Este tipo de análisis no admite feedback contextual.");
    }

    private static string? NormalizeToken(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    internal static EvaluationFeedbackDto ToDto(EvaluationFeedback feedback) =>
        new(
            feedback.Id,
            feedback.EvaluationId,
            feedback.LocationId,
            feedback.PlantId,
            feedback.Usefulness,
            feedback.ActionTaken,
            feedback.Observation,
            feedback.CreatedAt,
            feedback.UpdatedAt);

    private sealed record ResolvedFeedbackTarget(Guid LocationId, Guid? TargetPlantId);
}
