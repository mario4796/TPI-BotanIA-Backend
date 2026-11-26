using System.Text.Json;
using BotanIA.Api.Contracts.Plants;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plants")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PlantsController(
    IPlantCatalogQueryService catalogQueryService,
    IPlantLifecycleService lifecycleService,
    ISpeciesResolver speciesResolver,
    IPlantImageNormalizer imageNormalizer,
    ILogger<PlantsController> logger) : ControllerBase
{
    /// <summary>Obtiene el catálogo de plantas y semillas del usuario autenticado.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlantCatalogItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantCatalogItemDto>>> GetCatalog(
        [FromQuery] Guid? locationId,
        CancellationToken cancellationToken)
    {
        var plants = await catalogQueryService.GetCatalogAsync(User.GetUserId(), cancellationToken, locationId);
        return Ok(plants);
    }

    [HttpGet("species/search")]
    [ProducesResponseType<IReadOnlyList<SpeciesSuggestionDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<SpeciesSuggestionDto>>> SearchSpecies(
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return Ok(Array.Empty<SpeciesSuggestionDto>());
        }

        try
        {
            var suggestions = await speciesResolver.SearchAsync(q, cancellationToken);
            return Ok(suggestions);
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "No se pudo consultar el catálogo externo de especies.");
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "No se pudo consultar el catálogo de especies.",
                detail: "Revisá el nombre ingresado o intentá nuevamente en unos segundos.");
        }
    }

    /// <summary>Obtiene un resumen de las plantas del usuario autenticado.</summary>
    [HttpGet("summaries")]
    [ProducesResponseType<IReadOnlyList<PlantSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantSummaryDto>>> GetMyPlants(CancellationToken cancellationToken)
    {
        var plants = await catalogQueryService.GetMyPlantsAsync(User.GetUserId(), cancellationToken);
        return Ok(plants);
    }

    /// <summary>Obtiene la ficha de una planta o semilla por su identificador.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PlantSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<SeedlingSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlantOrSeedSheet(Guid id, CancellationToken cancellationToken)
    {
        var sheet = await catalogQueryService.GetSheetByIdAsync(id, User.GetUserId(), cancellationToken);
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

    /// <summary>Obtiene el detalle completo de una planta.</summary>
    [HttpGet("{id:guid}/detail")]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> GetPlantDetail(Guid id, CancellationToken cancellationToken)
    {
        var plant = await catalogQueryService.GetPlantDetailAsync(id, User.GetUserId(), cancellationToken);
        if (plant is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Planta no encontrada",
                Detail = $"No se encontró la planta con ID '{id}' para este usuario."
            });
        }

        return Ok(plant);
    }

    /// <summary>Crea una planta, opcionalmente con una fotografía.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithPlantFields)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithPlantFields)]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(
        [FromForm] CreatePlantFormRequest request,
        CancellationToken cancellationToken)
    {
        var name = request.Name?.Trim();
        var commonName = request.CommonName?.Trim();
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(commonName))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falta el nombre de la planta.",
                Detail = "Indicá el nombre de la ficha y el nombre común de la especie."
            });
        }

        if (name.Length > 200 || commonName.Length > 200 || request.ScientificName?.Length > 200)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Un nombre es demasiado largo.",
                Detail = "Los nombres no pueden superar los 200 caracteres."
            });
        }

        if (PlantRequestHelper.ValidateOptionalImage(request.Photo) is { } imageError)
        {
            return BadRequest(imageError);
        }

        if (request.LifecycleStage is not ("seed" or "seedling" or "juvenile" or "mature")
            || request.Environment is not (null or "indoor" or "outdoor" or "covered"))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Los datos de cultivo no son válidos.",
                Detail = "Revisá la etapa de vida y el ambiente seleccionado."
            });
        }

        if (!TryParseIdentification(request.IdentificationResult, out var identificationResult, out var parseError))
        {
            return parseError!;
        }

        await using var imageUpload = request.Photo?.OpenReadStream();
        Stream? image = null;
        if (imageUpload is not null)
        {
            try
            {
                image = await imageNormalizer.NormalizeAsync(imageUpload, cancellationToken);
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

        await using var normalizedImage = image;
        var command = new CreatePlantCommand(
            User.GetUserId(),
            name,
            commonName,
            string.IsNullOrWhiteSpace(request.ScientificName) ? null : request.ScientificName.Trim(),
            request.Category,
            request.LifecycleStage,
            request.Environment,
            request.PotType,
            request.PotVolumeLiters,
            request.AcquiredAt,
            request.Notes,
            request.LocationId,
            request.LocationAreaId,
            request.LocationName,
            normalizedImage,
            normalizedImage is null ? null : "image/jpeg",
            identificationResult);

        var createdPlant = await lifecycleService.CreatePlantAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetPlantDetail), new { id = createdPlant.Id }, createdPlant);
    }

    /// <summary>Quita una planta del catálogo conservando su historial archivado.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePlant(Guid id, CancellationToken cancellationToken)
    {
        var result = await lifecycleService.ArchivePlantAsync(id, User.GetUserId(), cancellationToken);
        return result == ArchivePlantResult.Success
            ? NoContent()
            : NotFound(new ProblemDetails
            {
                Title = "Planta no encontrada.",
                Detail = "No se encontró una planta activa con ese identificador para este usuario."
            });
    }

    /// <summary>Archiva una planta o semilla del usuario autenticado.</summary>
    [HttpPatch("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
    {
        var result = await lifecycleService.ArchivePlantAsync(id, User.GetUserId(), cancellationToken);
        return result switch
        {
            ArchivePlantResult.Success => NoContent(),
            ArchivePlantResult.AlreadyArchived => BadRequest(new ProblemDetails
            {
                Title = "Planta ya archivada",
                Detail = $"La planta con ID '{id}' ya se encuentra archivada."
            }),
            ArchivePlantResult.NotFound => NotFound(new ProblemDetails
            {
                Title = "Planta no encontrada",
                Detail = $"No se encontró la planta con ID '{id}' para este usuario."
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    /// <summary>Desarchiva una planta o semilla previamente archivada del usuario autenticado.</summary>
    [HttpPatch("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unarchive(Guid id, CancellationToken cancellationToken)
    {
        var result = await lifecycleService.UnarchivePlantAsync(id, User.GetUserId(), cancellationToken);
        return result switch
        {
            UnarchivePlantResult.Success => NoContent(),
            UnarchivePlantResult.NotArchived => BadRequest(new ProblemDetails
            {
                Title = "Planta no archivada",
                Detail = $"La planta con ID '{id}' no se encuentra archivada."
            }),
            UnarchivePlantResult.NotFound => NotFound(new ProblemDetails
            {
                Title = "Planta no encontrada",
                Detail = $"No se encontró la planta con ID '{id}' para este usuario."
            }),
            _ => StatusCode(StatusCodes.Status500InternalServerError)
        };
    }

    private bool TryParseIdentification(
        string? rawJson,
        out PlantIdentificationResult? result,
        out IActionResult? error)
    {
        result = null;
        error = null;
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return true;
        }

        if (rawJson.Length > 64 * 1024)
        {
            error = BadRequest(new ProblemDetails
            {
                Title = "El resultado de identificación es demasiado grande.",
                Detail = "El resultado no puede superar los 64 KB."
            });
            return false;
        }

        try
        {
            result = JsonSerializer.Deserialize<PlantIdentificationResult>(rawJson);
        }
        catch (JsonException)
        {
            error = BadRequest(new ProblemDetails
            {
                Title = "El resultado de identificación no es válido.",
                Detail = "Volvé a analizar la imagen o quitá el resultado antes de guardar."
            });
            return false;
        }

        if (result is null)
        {
            error = BadRequest(new ProblemDetails
            {
                Title = "El resultado de identificación no es válido.",
                Detail = "El resultado enviado está vacío."
            });
            return false;
        }

        return true;
    }
}
