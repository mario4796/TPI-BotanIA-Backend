using BotanIA.Api.Contracts.Plants;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plants")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class SeedlingsController(
    IPlantCatalogQueryService catalogQueryService,
    ISeedlingLifecycleService seedlingService,
    IPlantImageNormalizer imageNormalizer) : ControllerBase
{
    /// <summary>Obtiene la ficha de una semilla.</summary>
    [HttpGet("{id:guid}/seed")]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeedSheetDataDto>> GetSeedSheet(Guid id, CancellationToken cancellationToken)
    {
        var seed = await catalogQueryService.GetSeedSheetByIdAsync(id, User.GetUserId(), cancellationToken);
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

    /// <summary>Registra una nueva semilla para el usuario autenticado.</summary>
    [HttpPost("seeds")]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SeedSheetDataDto>> CreateSeed(
        [FromBody] CreateSeedRequest request,
        CancellationToken cancellationToken)
    {
        var commonName = string.IsNullOrWhiteSpace(request.CommonName)
            ? "Semilla sin identificar"
            : request.CommonName.Trim();

        var locationName = request.LocationName?.Trim();
        if (string.IsNullOrWhiteSpace(locationName))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falta el ambiente.",
                Detail = "Indicá el ambiente o la ubicación de la semilla."
            });
        }

        if (commonName.Length > 200 || request.ScientificName?.Length > 200 || locationName.Length > 200)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Un texto es demasiado largo.",
                Detail = "Los nombres no pueden superar los 200 caracteres."
            });
        }

        if (request.Environment is not ("indoor" or "outdoor" or "covered"))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "El entorno no es válido.",
                Detail = "Elegí interior, semicubierto o exterior."
            });
        }

        if (request.Quantity < 1)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La cantidad no es válida.",
                Detail = "La cantidad de semillas tiene que ser al menos 1."
            });
        }

        try
        {
            var created = await seedlingService.CreateSeedAsync(
                new CreateSeedCommand(
                    User.GetUserId(),
                    commonName,
                    request.ScientificName,
                    request.LocationId,
                    request.LocationAreaId,
                    locationName,
                    request.Environment,
                    request.PotType,
                    request.AcquiredAt,
                    request.Notes,
                    request.Quantity),
                cancellationToken);

            return CreatedAtAction(nameof(GetSeedSheet), new { id = created.Id }, created);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo guardar la semilla.",
                Detail = exception.Message
            });
        }
    }

    /// <summary>Convierte una semilla registrada en una planta.</summary>
    [HttpPost("seeds/{id:guid}/convert")]
    [ProducesResponseType<PlantCatalogItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantCatalogItemDto>> ConvertSeedToPlant(
        Guid id,
        CancellationToken cancellationToken)
    {
        var convertedPlant = await seedlingService.ConvertSeedToPlantAsync(id, User.GetUserId(), cancellationToken);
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

    /// <summary>Marca una planta como trasplantada (seedling -> mature).</summary>
    [HttpPost("{id:guid}/transplant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Transplant(Guid id, CancellationToken cancellationToken)
    {
        try
        {
            var ok = await seedlingService.TransplantPlantAsync(id, User.GetUserId(), cancellationToken);
            if (!ok)
            {
                return NotFound(new ProblemDetails
                {
                    Title = "Planta no encontrada",
                    Detail = $"No se encontró la planta con ID '{id}' para este usuario."
                });
            }

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se puede realizar el trasplante",
                Detail = ex.Message
            });
        }
    }

    /// <summary>Sube la primera foto real del brote y devuelve la ficha actualizada.</summary>
    [HttpPost("seeds/{id:guid}/photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithPlantFields)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithPlantFields)]
    [ProducesResponseType<SeedlingSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadSeedlingPhoto(
        Guid id,
        [FromForm] UploadSeedlingPhotoRequest request,
        CancellationToken cancellationToken)
    {
        if (PlantRequestHelper.ValidateRequiredImage(request.Photo) is { } imageError)
        {
            return BadRequest(imageError);
        }

        SeedlingSheetDataDto? updatedSheet;
        await using (var upload = request.Photo!.OpenReadStream())
        {
            try
            {
                await using var imageStream = await imageNormalizer.NormalizeAsync(upload, cancellationToken);
                updatedSheet = await seedlingService.UploadSeedlingPhotoAsync(
                    id,
                    User.GetUserId(),
                    imageStream,
                    "image/jpeg",
                    cancellationToken);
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

        if (updatedSheet is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Brote no encontrado",
                Detail = $"No se encontró el plantín con ID '{id}' para este usuario."
            });
        }

        return Ok(updatedSheet);
    }

    [HttpPut("{id:guid}/seedling-milestones/{milestone}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetSeedlingMilestone(
        Guid id,
        string milestone,
        [FromBody] SetMilestoneRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await seedlingService.SetSeedlingMilestoneAsync(
                id,
                User.GetUserId(),
                milestone,
                request.Completed,
                cancellationToken);
            return updated ? NoContent() : NotFound();
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo actualizar el hito.",
                Detail = exception.Message
            });
        }
    }
}
