using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/evaluations")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class EvaluationsController(IEvaluationFeedbackService feedbackService) : ControllerBase
{
    /// <summary>Obtiene el detalle de una evaluación persistida y su feedback asociado.</summary>
    [HttpGet("{evaluationId:guid}")]
    [ProducesResponseType<EvaluationDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EvaluationDetailDto>> GetById(
        Guid evaluationId,
        CancellationToken cancellationToken)
    {
        var result = await feedbackService.GetEvaluationAsync(
            evaluationId,
            User.GetRequiredUserId(),
            cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Obtiene el feedback del propietario para una evaluación y destino opcional.</summary>
    [HttpGet("{evaluationId:guid}/feedback")]
    [ProducesResponseType<EvaluationFeedbackDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EvaluationFeedbackDto>> GetFeedback(
        Guid evaluationId,
        [FromQuery] Guid? plantId,
        CancellationToken cancellationToken)
    {
        var result = await feedbackService.GetFeedbackAsync(
            evaluationId,
            User.GetRequiredUserId(),
            plantId,
            cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Crea o actualiza el feedback del propietario sobre una evaluación completada.</summary>
    [HttpPut("{evaluationId:guid}/feedback")]
    [ProducesResponseType<EvaluationFeedbackDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EvaluationFeedbackDto>> UpsertFeedback(
        Guid evaluationId,
        UpsertEvaluationFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        var result = await feedbackService.UpsertFeedbackAsync(
            evaluationId,
            User.GetRequiredUserId(),
            request,
            cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>Elimina de forma idempotente el feedback de una evaluación para futuras consultas.</summary>
    [HttpDelete("{evaluationId:guid}/feedback")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> DeleteFeedback(
        Guid evaluationId,
        [FromQuery] Guid? plantId,
        CancellationToken cancellationToken)
    {
        var result = await feedbackService.DeleteFeedbackAsync(
            evaluationId,
            User.GetRequiredUserId(),
            plantId,
            cancellationToken);
        return result.Status switch
        {
            EvaluationFeedbackStatus.Success => NoContent(),
            _ => ErrorResult(result.Status, result.ErrorTitle, result.ErrorDetail)
        };
    }

    private ActionResult<T> ToActionResult<T>(EvaluationFeedbackResult<T> result) =>
        result.Status switch
        {
            EvaluationFeedbackStatus.Success => Ok(result.Value),
            _ => ErrorResult(result.Status, result.ErrorTitle, result.ErrorDetail)
        };

    private ObjectResult ErrorResult(
        EvaluationFeedbackStatus status,
        string? title,
        string? detail) =>
        status switch
        {
            EvaluationFeedbackStatus.NotFound => NotFound(new ProblemDetails
            {
                Title = title ?? "Recurso no encontrado.",
                Detail = detail
            }),
            EvaluationFeedbackStatus.ValidationError => BadRequest(new ProblemDetails
            {
                Title = title ?? "Solicitud inválida.",
                Detail = detail
            }),
            EvaluationFeedbackStatus.Conflict => Conflict(new ProblemDetails
            {
                Title = title ?? "Operación no compatible.",
                Detail = detail
            }),
            _ => Problem(statusCode: StatusCodes.Status500InternalServerError)
        };
}
