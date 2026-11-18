using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Guidance.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class EvaluationsControllerTests
{
    [Fact]
    public async Task queLosEndpointsDeEvaluacionesExijanSesionActiva()
    {
        using var app = new ApiTestFactory();
        var evaluationId = Guid.NewGuid();
        var client = app.Client();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/evaluations/{evaluationId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/evaluations/{evaluationId}/feedback")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PutAsJsonAsync($"/api/evaluations/{evaluationId}/feedback", new UpsertEvaluationFeedbackRequest(null, "useful", null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync($"/api/evaluations/{evaluationId}/feedback")).StatusCode);
        app.EvaluationFeedback.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlGuardarConsultarYBorrarFeedbackDevuelvaLosCodigosEsperados()
    {
        using var app = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var dto = new EvaluationFeedbackDto(
            Guid.NewGuid(),
            evaluationId,
            locationId,
            plantId,
            "useful",
            "all",
            "Mejoró en dos días",
            now,
            now);

        app.EvaluationFeedback
            .Setup(s => s.UpsertFeedbackAsync(
                evaluationId,
                userId,
                It.Is<UpsertEvaluationFeedbackRequest>(r => r.Usefulness == "useful" && r.ActionTaken == "all"),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(EvaluationFeedbackResult<EvaluationFeedbackDto>.Ok(dto));

        app.EvaluationFeedback
            .Setup(s => s.GetFeedbackAsync(evaluationId, userId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(EvaluationFeedbackResult<EvaluationFeedbackDto>.Ok(dto));

        app.EvaluationFeedback
            .Setup(s => s.DeleteFeedbackAsync(evaluationId, userId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(EvaluationFeedbackResult<bool>.Ok(true));

        using var client = app.AuthenticatedClient(userId);

        var putResponse = await client.PutAsJsonAsync(
            $"/api/evaluations/{evaluationId}/feedback",
            new UpsertEvaluationFeedbackRequest(null, "useful", "all", "Mejoró en dos días"));
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);
        var saved = await putResponse.Content.ReadFromJsonAsync<EvaluationFeedbackDto>();
        Assert.Equal(dto.Id, saved?.Id);

        var getResponse = await client.GetAsync($"/api/evaluations/{evaluationId}/feedback");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var deleteResponse = await client.DeleteAsync($"/api/evaluations/{evaluationId}/feedback");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public async Task queAlFallarValidacionConflictoOAusenciaDevuelva400_409_Y404()
    {
        using var app = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        app.EvaluationFeedback
            .Setup(s => s.UpsertFeedbackAsync(
                evaluationId,
                userId,
                It.IsAny<UpsertEvaluationFeedbackRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(EvaluationFeedbackResult<EvaluationFeedbackDto>.Invalid("Utilidad inválida.", "Valor no permitido."));

        app.EvaluationFeedback
            .Setup(s => s.GetFeedbackAsync(evaluationId, userId, plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(EvaluationFeedbackResult<EvaluationFeedbackDto>.Conflict("Evaluación no completada.", "No admite feedback."));

        app.EvaluationFeedback
            .Setup(s => s.GetEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(EvaluationFeedbackResult<EvaluationDetailDto>.NotFound("Evaluación no encontrada.", "No existe."));

        using var client = app.AuthenticatedClient(userId);

        var badRequest = await client.PutAsJsonAsync(
            $"/api/evaluations/{evaluationId}/feedback",
            new UpsertEvaluationFeedbackRequest(null, "otro", null, null));
        Assert.Equal(HttpStatusCode.BadRequest, badRequest.StatusCode);

        var conflict = await client.GetAsync($"/api/evaluations/{evaluationId}/feedback?plantId={plantId}");
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        var notFound = await client.GetAsync($"/api/evaluations/{evaluationId}");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }
}
