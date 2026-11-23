using System.Text.Json;
using BotanIA.Api.Contracts.Plants;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plants")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PlantAnalysisController(
    IPlantIdentificationWorkflowService workflowService,
    ILogger<PlantAnalysisController> logger) : ControllerBase
{
    /// <summary>Identifica una planta a partir de una imagen.</summary>
    [AllowAnonymous]
    [HttpPost("analyze")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithMetadata)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithMetadata)]
    [ProducesResponseType<PlantIdentificationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public Task<IActionResult> Analyze(
        [FromForm] AnalyzePlantFormRequest request,
        CancellationToken cancellationToken) =>
        AnalyzeImage(request.Photo, request.SuggestedName, detailed: false, cancellationToken);

    /// <summary>Vuelve a identificar una planta realizando un análisis más detallado.</summary>
    [AllowAnonymous]
    [HttpPost("analyze/reidentify")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithMetadata)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithMetadata)]
    [ProducesResponseType<PlantIdentificationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public Task<IActionResult> Reidentify(
        [FromForm] AnalyzePlantFormRequest request,
        CancellationToken cancellationToken) =>
        AnalyzeImage(request.Photo, request.SuggestedName, detailed: true, cancellationToken);

    /// <summary>Completa con IA los datos de una ficha a partir del nombre de la especie.</summary>
    [AllowAnonymous]
    [HttpPost("complete-sheet")]
    [ProducesResponseType<PlantIdentificationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CompleteSheet(
        [FromBody] CompletePlantSheetRequest request,
        CancellationToken cancellationToken)
    {
        var commonName = request.CommonName?.Trim();
        if (string.IsNullOrWhiteSpace(commonName))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falta el nombre de la especie.",
                Detail = "Ingresá el nombre común para completar la ficha."
            });
        }

        if (commonName.Length > PlantRequestHelper.MaxSuggestedNameLength)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "El nombre de la especie es demasiado largo.",
                Detail = $"El nombre no puede superar los {PlantRequestHelper.MaxSuggestedNameLength} caracteres."
            });
        }

        var scientificName = request.ScientificName?.Trim();
        if (scientificName?.Length > PlantRequestHelper.MaxSuggestedNameLength)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "El nombre científico es demasiado largo.",
                Detail = $"El nombre no puede superar los {PlantRequestHelper.MaxSuggestedNameLength} caracteres."
            });
        }

        var result = await workflowService.CompleteManualSheetAsync(
            commonName,
            scientificName,
            cancellationToken);
        return Ok(result);
    }

    private async Task<IActionResult> AnalyzeImage(
        IFormFile? photo,
        string? suggestedName,
        bool detailed,
        CancellationToken cancellationToken)
    {
        if (PlantRequestHelper.ValidateRequiredImage(photo, requireJpgOrPng: detailed) is { } imageError)
        {
            return BadRequest(imageError);
        }

        suggestedName = suggestedName?.Trim();
        if (suggestedName?.Length > PlantRequestHelper.MaxSuggestedNameLength)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "El nombre sugerido es demasiado largo.",
                Detail = $"El nombre no puede superar los {PlantRequestHelper.MaxSuggestedNameLength} caracteres."
            });
        }

        try
        {
            await using var upload = photo!.OpenReadStream();
            var result = await workflowService.AnalyzeImageAsync(
                upload,
                photo.ContentType,
                suggestedName,
                detailed,
                cancellationToken);

            return Ok(result);
        }
        catch (HttpRequestException exception)
        {
            var providerName = detailed ? "Pl@ntNet" : "LM Studio";
            logger.LogWarning(exception, "No se pudo completar el análisis de la planta con {Provider}.", providerName);
            if (!detailed && exception.StatusCode == System.Net.HttpStatusCode.Conflict)
            {
                return Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "No se puede determinar qué modelo usar.",
                    detail: exception.Message);
            }

            if (exception.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                return Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: $"{providerName} alcanzó su límite de consultas.",
                    detail: exception.Message);
            }

            if (exception.StatusCode is { } statusCode && (int)statusCode is >= 400 and < 500)
            {
                return Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: $"{providerName} rechazó la solicitud de análisis.",
                    detail: detailed
                        ? exception.Message
                        : "Verificá la compatibilidad del modelo y volvé a intentar.");
            }

            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: $"{providerName} no está disponible.",
                detail: detailed
                    ? "Verificá la configuración de PlantNet:ApiKey y la conexión a internet."
                    : "Verificá que el servidor local de LM Studio esté iniciado y que el modelo esté cargado.");
        }
        catch (JsonException exception)
        {
            var providerName = detailed ? "Pl@ntNet" : "LM Studio";
            logger.LogWarning(exception, "{Provider} devolvió una respuesta inválida al analizar la planta.", providerName);
            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: $"La respuesta de {providerName} no tiene el formato esperado.",
                detail: "Volvé a intentar el análisis.");
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen no se pudo procesar.",
                Detail = exception.Message
            });
        }
        catch (ArgumentException exception) when (detailed)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen no es compatible con Pl@ntNet.",
                Detail = exception.Message
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation("El cliente canceló el análisis de la planta.");
            return StatusCode(499);
        }
        catch (OperationCanceledException)
        {
            return Problem(
                statusCode: StatusCodes.Status504GatewayTimeout,
                title: "El análisis demoró demasiado.",
                detail: "Volvé a intentar el análisis.");
        }
    }
}
