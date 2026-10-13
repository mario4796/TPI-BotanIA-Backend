using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using BotanIA.Application.Plants;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlantsController(
    IPlantService plantService,
    IPlantImageAnalyzer plantImageAnalyzer,
    ILogger<PlantsController> logger) : ControllerBase
{
    private const long MaxImageSizeBytes = 12 * 1024 * 1024;
    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlantCatalogItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantCatalogItemDto>>> GetCatalog(
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var targetUserId = userId ?? Guid.Parse("00000000-0000-0000-0000-000000000001");
        var plants = await plantService.GetCatalogAsync(targetUserId, cancellationToken);
        return Ok(plants);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<PlantSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlantOrSeedSheet(
        Guid id,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var targetUserId = userId ?? Guid.Parse("00000000-0000-0000-0000-000000000001");
        var sheet = await plantService.GetSheetByIdAsync(id, targetUserId, cancellationToken);
        if (sheet is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Planta o semilla no encontrada",
                Detail = $"No se encontró el recurso con ID '{id}' para este usuario."
            });
        }

        return Ok(sheet);
    }

    [HttpGet("{id:guid}/seed")]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeedSheetDataDto>> GetSeedSheet(
        Guid id,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var targetUserId = userId ?? Guid.Parse("00000000-0000-0000-0000-000000000001");
        var seed = await plantService.GetSeedSheetByIdAsync(id, targetUserId, cancellationToken);
        if (seed is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Semilla no encontrada",
                Detail = $"No se encontró la semilla con ID '{id}' para este usuario."
            });
        }

        return Ok(seed);
    }

    [HttpPost("seeds/{id:guid}/convert")]
    [ProducesResponseType<PlantCatalogItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantCatalogItemDto>> ConvertSeedToPlant(
        Guid id,
        [FromQuery] Guid? userId,
        CancellationToken cancellationToken)
    {
        var targetUserId = userId ?? Guid.Parse("00000000-0000-0000-0000-000000000001");
        var convertedPlant = await plantService.ConvertSeedToPlantAsync(id, targetUserId, cancellationToken);
        if (convertedPlant is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Semilla no encontrada",
                Detail = $"No se encontró la semilla con ID '{id}' para este usuario."
            });
        }

        return Ok(convertedPlant);
    }

    [HttpPost("analyze")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImageSizeBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageSizeBytes + 64 * 1024)]
    [ProducesResponseType<PlantIdentificationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Analyze(
        [FromForm] IFormFile? photo,
        CancellationToken cancellationToken)
    {
        if (photo is null || photo.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falta la imagen.",
                Detail = "Seleccioná una imagen JPG, PNG o WEBP de hasta 12 MB."
            });
        }

        if (photo.Length > MaxImageSizeBytes)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen es demasiado grande.",
                Detail = "El tamaño máximo permitido es 12 MB."
            });
        }

        if (!AllowedContentTypes.Contains(photo.ContentType))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Formato de imagen no compatible.",
                Detail = "Los formatos permitidos son JPG, PNG y WEBP."
            });
        }

        try
        {
            await using var image = photo.OpenReadStream();
            var result = await plantImageAnalyzer.AnalyzeAsync(
                image,
                photo.ContentType,
                cancellationToken);
            return Ok(result);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "No se pudo conectar con LM Studio para analizar la planta.");
            if (exception.StatusCode is { } statusCode && (int)statusCode is >= 400 and < 500)
            {
                return Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: "LM Studio rechazó la solicitud de análisis.",
                    detail: "Verificá la compatibilidad del modelo y volvé a intentar.");
            }

            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "LM Studio no está disponible.",
                detail: "Verificá que el servidor local de LM Studio esté iniciado y que el modelo esté cargado.");
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "LM Studio devolvió una respuesta inválida al analizar la planta.");
            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "La respuesta de LM Studio no tiene el formato esperado.",
                detail: "Volvé a intentar el análisis.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Problem(
                statusCode: StatusCodes.Status504GatewayTimeout,
                title: "El análisis demoró demasiado.",
                detail: "Volvé a intentar el análisis.");
        }
    }
}
