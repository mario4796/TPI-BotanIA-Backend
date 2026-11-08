using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using BotanIA.Application.Interests;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class InterestsController(
    IInterestService interestService,
    IPlantImageNormalizer imageNormalizer,
    ILogger<InterestsController> logger) : ControllerBase
{
    private const long MaxImageSizeBytes = 12 * 1024 * 1024;
    private const int MaxTextLength = 200;
    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<InterestItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<InterestItemDto>>> GetAll(
        CancellationToken cancellationToken)
    {
        return Ok(await interestService.GetAllAsync(GetCurrentUserId(), cancellationToken));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<InterestItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InterestItemDto>> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var item = await interestService.GetByIdAsync(
            id,
            GetCurrentUserId(),
            cancellationToken);
        return item is null
            ? NotFound(new ProblemDetails
            {
                Title = "Inter?s no encontrado",
                Detail = "No se encontr? esa planta en tu lista de inter?s."
            })
            : Ok(item);
    }

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImageSizeBytes + 128 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageSizeBytes + 128 * 1024)]
    [ProducesResponseType<InterestItemDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<InterestItemDto>> Create(
        [FromForm] CreateInterestRequest request,
        CancellationToken cancellationToken)
    {
        var commonName = request.CommonName?.Trim();
        if (string.IsNullOrWhiteSpace(commonName))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falta el nombre de la planta.",
                Detail = "El diagn?stico debe incluir un nombre com?n o cient?fico."
            });
        }

        if (commonName.Length > MaxTextLength
            || request.ScientificName?.Length > MaxTextLength
            || request.Category?.Length > MaxTextLength)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Un dato es demasiado largo.",
                Detail = $"Los textos no pueden superar los {MaxTextLength} caracteres."
            });
        }

        var photo = request.Photo;
        if (photo is { } uploadedPhoto
            && (uploadedPhoto.Length == 0
                || uploadedPhoto.Length > MaxImageSizeBytes
                || !AllowedContentTypes.Contains(uploadedPhoto.ContentType)))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen no es v?lida.",
                Detail = "Seleccion? una imagen JPG, PNG o WEBP de hasta 12 MB."
            });
        }

        PlantIdentificationResult? result;
        try
        {
            result = JsonSerializer.Deserialize<PlantIdentificationResult>(
                request.AnalysisResult ?? string.Empty);
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "Se recibi? un diagn?stico de inter?s con JSON inv?lido.");
            result = null;
        }

        if (result is null)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "El diagn?stico no es v?lido.",
                Detail = "Volv? a analizar la planta antes de agregarla a tu lista de inter?s."
            });
        }

        try
        {
            await using var upload = photo?.OpenReadStream();
            await using var normalizedPhoto = upload is null
                ? null
                : await imageNormalizer.NormalizeAsync(upload, cancellationToken);

            var created = await interestService.CreateAsync(
                new CreateInterestCommand(
                    GetCurrentUserId(),
                    commonName,
                    request.ScientificName?.Trim(),
                    request.Category?.Trim(),
                    result.Confianza,
                    result.Habito,
                    result.DiagnosticoVisual,
                    result.FichaPlanta?.DemandaAgua ?? "desconocida",
                    result.FichaPlanta?.LuzRecomendada,
                    result.FichaPlanta?.SustratoRecomendado,
                    result.FichaPlanta?.CriterioRiego,
                    result.Advertencias,
                    normalizedPhoto,
                    normalizedPhoto is null ? null : "image/jpeg"),
                cancellationToken);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "La planta ya est? en tu lista de inter?s.",
                Detail = exception.Message
            });
        }
        catch (InvalidDataException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen no se pudo procesar.",
                Detail = exception.Message
            });
        }
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid id,
        CancellationToken cancellationToken)
    {
        var deleted = await interestService.DeleteAsync(
            id,
            GetCurrentUserId(),
            cancellationToken);

        return deleted
            ? NoContent()
            : NotFound(new ProblemDetails
            {
                Title = "Inter?s no encontrado",
                Detail = "No se encontr? esa planta en tu lista de inter?s."
            });
    }

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                    ?? User.FindFirst("sub")?.Value;

        if (Guid.TryParse(value, out var userId))
        {
            return userId;
        }

        throw new UnauthorizedAccessException(
            "El token no contiene un identificador de usuario v?lido.");
    }

    public sealed class CreateInterestRequest
    {
        public string? CommonName { get; set; }
        public string? ScientificName { get; set; }
        public string? Category { get; set; }
        public string? AnalysisResult { get; set; }
        public IFormFile? Photo { get; set; }
    }
}
