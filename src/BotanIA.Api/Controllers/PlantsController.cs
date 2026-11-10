using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public class PlantsController(
    IPlantService plantService,
    IPlantImageAnalyzer plantImageAnalyzer,
    IPlantSpeciesIdentifier plantSpeciesIdentifier,
    ISpeciesResolver speciesResolver,
    IPlantPhotoStorage plantPhotoStorage,
    IPlantImageNormalizer imageNormalizer,
    ILogger<PlantsController> logger) : ControllerBase
{
    private const long MaxImageSizeBytes = 12 * 1024 * 1024;
    private const int MaxSuggestedNameLength = 200;
    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    private Guid GetCurrentUserId()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                          ?? User.FindFirst("sub")?.Value;

        if (string.IsNullOrEmpty(userIdValue) || !Guid.TryParse(userIdValue, out var userId))
        {
            throw new UnauthorizedAccessException("El token no contiene un identificador de usuario válido.");
        }

        return userId;
    }

    /// <summary>Obtiene el catálogo de plantas y semillas del usuario autenticado.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PlantCatalogItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantCatalogItemDto>>> GetCatalog(
        [FromQuery] Guid? locationId,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var plants = await plantService.GetCatalogAsync(userId, cancellationToken, locationId);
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

    /// <summary>Quita una planta del catálogo conservando su historial archivado.</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePlant(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await plantService.ArchivePlantAsync(id, GetCurrentUserId(), cancellationToken);
        return result == ArchivePlantResult.Success
            ? NoContent()
            : NotFound(new ProblemDetails
            {
                Title = "Planta no encontrada.",
                Detail = "No se encontró una planta activa con ese identificador para este usuario."
            });
    }

    /// <summary>Obtiene la ficha de una planta o semilla por su identificador.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<PlantSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<SeedlingSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlantOrSeedSheet(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var sheet = await plantService.GetSheetByIdAsync(id, userId, cancellationToken);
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

    /// <summary>Obtiene la ficha de una semilla.</summary>
    [HttpGet("{id:guid}/seed")]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeedSheetDataDto>> GetSeedSheet(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var seed = await plantService.GetSeedSheetByIdAsync(id, userId, cancellationToken);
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

    /// <summary>Convierte una semilla registrada en una planta.</summary>
    [HttpPost("seeds/{id:guid}/convert")]
    [ProducesResponseType<PlantCatalogItemDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantCatalogItemDto>> ConvertSeedToPlant(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var convertedPlant = await plantService.ConvertSeedToPlantAsync(id, userId, cancellationToken);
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
    public async Task<IActionResult> Transplant(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        try
        {
            var ok = await plantService.TransplantPlantAsync(id, userId, cancellationToken);
            if (!ok)
            {
                return NotFound(new ProblemDetails
                {
                    Title = "Planta no encontrada",
                    Detail = $"No se encontró la planta con ID '{id}' para este usuario."
                });
            }

            // Respuesta sin contenido; el frontend recargará la ficha con GET /api/plants/{id}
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

    /// <summary>Compara una foto actual con la foto original de la planta.</summary>
    [HttpPost("{id:guid}/diagnosis")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImageSizeBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageSizeBytes + 64 * 1024)]
    [ProducesResponseType<PlantComparisonDiagnosisDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> DiagnoseByPhotoComparison(
        Guid id,
        [FromForm] PlantDiagnosisPhotoRequest request,
        CancellationToken cancellationToken)
    {
        var photo = request.Photo;
        if (photo is null || photo.Length == 0)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Falta la foto actual.",
                Detail = "Seleccioná una foto reciente de la planta para compararla con la original."
            });
        }

        if (photo.Length > MaxImageSizeBytes || !AllowedContentTypes.Contains(photo.ContentType))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La foto no es válida.",
                Detail = "Seleccioná una imagen JPG, PNG o WEBP de hasta 12 MB."
            });
        }

        try
        {
            await using var upload = photo.OpenReadStream();
            await using var image = await imageNormalizer.NormalizeAsync(upload, cancellationToken);
            var result = await plantService.DiagnoseByPhotoComparisonAsync(
                id,
                GetCurrentUserId(),
                image,
                "image/jpeg",
                cancellationToken);
            if (result is null)
            {
                return NotFound(new ProblemDetails
                {
                    Title = "Planta no encontrada.",
                    Detail = "No se encontró la planta para el usuario autenticado."
                });
            }

            return Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "No se puede comparar la planta.",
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
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "LM Studio no pudo comparar las fotos de la planta {PlantId}.", id);
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "No se pudo analizar la planta.",
                detail: "Verificá que LM Studio esté iniciado y tenga un modelo compatible cargado. La foto actual no se guardó.");
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "LM Studio agotó el tiempo de espera al comparar las fotos de la planta {PlantId}.", id);
            return Problem(
                statusCode: StatusCodes.Status504GatewayTimeout,
                title: "El análisis tardó demasiado.",
                detail: "LM Studio no terminó de analizar las imágenes dentro del tiempo límite. La foto actual no se guardó. Probá con un modelo más rápido o revisá la aceleración por GPU en LM Studio.");
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "LM Studio devolvió un diagnóstico inválido para la planta {PlantId}.", id);
            return Problem(
                statusCode: StatusCodes.Status502BadGateway,
                title: "El análisis devolvió una respuesta inválida.",
                detail: "Volvé a intentar el diagnóstico. La foto actual no se guardó.");
        }
    }

    /// <summary>Archiva una planta o semilla del usuario autenticado.</summary>
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Archive(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var result = await plantService.ArchivePlantAsync(id, userId, cancellationToken);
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
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unarchive(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var result = await plantService.UnarchivePlantAsync(id, userId, cancellationToken);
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

    /// <summary>Obtiene un resumen de las plantas del usuario autenticado.</summary>
    [HttpGet("summaries")]
    [ProducesResponseType<IReadOnlyList<PlantSummaryDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PlantSummaryDto>>> GetMyPlants(
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var plants = await plantService.GetMyPlantsAsync(userId, cancellationToken);
        return Ok(plants);
    }

    /// <summary>Obtiene el detalle completo de una planta.</summary>
    [HttpGet("{id:guid}/detail")]
    [ProducesResponseType<PlantDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantDetailDto>> GetPlantDetail(
        Guid id,
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var plant = await plantService.GetPlantDetailAsync(id, userId, cancellationToken);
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

    /// <summary>Archiva una foto sin eliminarla ni borrar su diagnóstico asociado.</summary>
    [HttpPatch("{id:guid}/photos/{photoId:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchivePhoto(
        Guid id,
        Guid photoId,
        CancellationToken cancellationToken)
    {
        var archived = await plantService.ArchivePhotoAsync(
            id,
            photoId,
            GetCurrentUserId(),
            cancellationToken);
        return archived
            ? NoContent()
            : NotFound(new ProblemDetails
            {
                Title = "Foto no encontrada",
                Detail = "No se encontró la foto para esta planta y usuario."
            });
    }

    /// <summary>Elimina una foto y los resultados de diagnóstico asociados.</summary>
    [HttpDelete("{id:guid}/photos/{photoId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeletePhoto(
        Guid id,
        Guid photoId,
        CancellationToken cancellationToken)
    {
        var deleted = await plantService.DeletePhotoAsync(
            id,
            photoId,
            GetCurrentUserId(),
            cancellationToken);
        return deleted
            ? NoContent()
            : NotFound(new ProblemDetails
            {
                Title = "Foto no encontrada",
                Detail = "No se encontró la foto para esta planta y usuario."
            });
    }

    /// <summary>Crea una planta, opcionalmente con una fotografía.</summary>
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImageSizeBytes + 128 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageSizeBytes + 128 * 1024)]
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

        if (request.Photo is { } photo
            && (photo.Length == 0
                || photo.Length > MaxImageSizeBytes
                || !AllowedContentTypes.Contains(photo.ContentType)))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen no es válida.",
                Detail = "Seleccioná una imagen JPG, PNG o WEBP de hasta 12 MB."
            });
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

        PlantIdentificationResult? identificationResult = null;
        if (!string.IsNullOrWhiteSpace(request.IdentificationResult))
        {
            if (request.IdentificationResult.Length > 64 * 1024)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "El resultado de identificación es demasiado grande.",
                    Detail = "El resultado no puede superar los 64 KB."
                });
            }

            try
            {
                identificationResult = JsonSerializer.Deserialize<PlantIdentificationResult>(
                    request.IdentificationResult);
            }
            catch (JsonException)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "El resultado de identificación no es válido.",
                    Detail = "Volvé a analizar la imagen o quitá el resultado antes de guardar."
                });
            }

            if (identificationResult is null)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "El resultado de identificación no es válido.",
                    Detail = "El resultado enviado está vacío."
                });
            }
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
        var currentUserId = GetCurrentUserId();
        var command = new CreatePlantCommand(
            currentUserId,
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

        var createdPlant = await plantService.CreatePlantAsync(command, cancellationToken);
        return CreatedAtAction(nameof(GetPlantDetail), new { id = createdPlant.Id }, createdPlant);
    }


    // 2. El Endpoint
    /// <summary>Sube la primera foto real del brote y devuelve la ficha actualizada.</summary>
    [HttpPost("seeds/{id:guid}/photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImageSizeBytes + 128 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageSizeBytes + 128 * 1024)]
    [ProducesResponseType<SeedlingSheetDataDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UploadSeedlingPhoto(
        Guid id,
        [FromForm] UploadSeedlingPhotoRequest request,
        CancellationToken cancellationToken)
    {
        var photo = request.Photo;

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

        var userId = GetCurrentUserId();
        SeedlingSheetDataDto? updatedSheet;
        await using (var upload = photo.OpenReadStream())
        {
            try
            {
                await using var imageStream = await imageNormalizer.NormalizeAsync(upload, cancellationToken);
                updatedSheet = await plantService.UploadSeedlingPhotoAsync(
                    id,
                    userId,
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
    /// <summary>Descarga una fotografía almacenada de una planta.</summary>
    [AllowAnonymous]
    [HttpGet("photos/{storageKey}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPhoto(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            var photo = await plantPhotoStorage.OpenReadAsync(storageKey, cancellationToken);
            var contentType = Path.GetExtension(storageKey) switch
            {
                ".jpg" => "image/jpeg",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };
            return File(photo, contentType);
        }
        catch (FileNotFoundException)
        {
            return NotFound();
        }
        catch (DirectoryNotFoundException)
        {
            return NotFound();
        }
    }

    /// <summary>Identifica una planta a partir de una imagen.</summary>
    [AllowAnonymous]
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
        [FromForm] AnalyzePlantFormRequest request,
        CancellationToken cancellationToken)
    {
        return await AnalyzeImage(request.Photo, request.SuggestedName, detailed: false, cancellationToken);
    }

    /// <summary>Vuelve a identificar una planta realizando un análisis más detallado.</summary>
    [AllowAnonymous]
    [HttpPost("analyze/reidentify")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxImageSizeBytes + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxImageSizeBytes + 64 * 1024)]
    [ProducesResponseType<PlantIdentificationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status502BadGateway)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> Reidentify(
        [FromForm] AnalyzePlantFormRequest request,
        CancellationToken cancellationToken)
    {
        return await AnalyzeImage(request.Photo, request.SuggestedName, detailed: true, cancellationToken);
    }

    private async Task<IActionResult> AnalyzeImage(
        IFormFile? photo,
        string? suggestedName,
        bool detailed,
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

        suggestedName = suggestedName?.Trim();
        if (suggestedName?.Length > MaxSuggestedNameLength)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "El nombre sugerido es demasiado largo.",
                Detail = $"El nombre no puede superar los {MaxSuggestedNameLength} caracteres."
            });
        }

        if (detailed && photo.ContentType is not ("image/jpeg" or "image/png"))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Formato no compatible con Pl@ntNet.",
                Detail = "Para regenerar la ficha, seleccioná una imagen JPG o PNG."
            });
        }

        var plantNetUsed = detailed;
        try
        {
            var normalizedName = string.IsNullOrWhiteSpace(suggestedName) ? null : suggestedName;
            PlantIdentificationResult result;
            await using var upload = photo.OpenReadStream();
            await using var image = await imageNormalizer.NormalizeAsync(upload, cancellationToken);
            if (detailed)
            {
                result = await plantSpeciesIdentifier.IdentifyAsync(
                    image,
                    "image/jpeg",
                    cancellationToken);
                if (HasPlantIdentification(result))
                {
                    result = await CompleteMissingCareDataAsync(result, cancellationToken);
                }
            }
            else
            {
                result = await plantImageAnalyzer.AnalyzeAsync(
                    image,
                    "image/jpeg",
                    normalizedName,
                    cancellationToken);

                if (!HasPlantIdentification(result)
                    || string.Equals(result.Confianza, "baja", StringComparison.OrdinalIgnoreCase))
                {
                    logger.LogInformation(
                        "LM Studio no identificó la planta con suficiente confianza; se intentará identificarla con Pl@ntNet.");
                    plantNetUsed = true;
                    image.Position = 0;
                    result = await plantSpeciesIdentifier.IdentifyAsync(
                        image,
                        "image/jpeg",
                        cancellationToken);
                }
                if (plantNetUsed && HasPlantIdentification(result))
                {
                    result = await CompleteMissingCareDataAsync(result, cancellationToken);
                }
            }

            return Ok(result);
        }
        catch (HttpRequestException exception)
        {
            var providerName = plantNetUsed ? "Pl@ntNet" : "LM Studio";
            logger.LogWarning(exception, "No se pudo completar el análisis de la planta con {Provider}.", providerName);
            if (!plantNetUsed && exception.StatusCode == System.Net.HttpStatusCode.Conflict)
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
                        detail: plantNetUsed
                        ? exception.Message
                        : "Verificá la compatibilidad del modelo y volvé a intentar.");
            }

            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: $"{providerName} no está disponible.",
                detail: plantNetUsed
                    ? "Verificá la configuración de PlantNet:ApiKey y la conexión a internet."
                    : "Verificá que el servidor local de LM Studio esté iniciado y que el modelo esté cargado.");
        }
        catch (JsonException exception)
        {
            var providerName = plantNetUsed ? "Pl@ntNet" : "LM Studio";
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
        catch (ArgumentException exception) when (plantNetUsed)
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

    private static bool HasPlantIdentification(PlantIdentificationResult result)
    {
        return IsUsablePlantName(result.Planta)
            || IsUsablePlantName(result.FichaPlanta?.NombreCientifico);
    }

    private static bool IsUsablePlantName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var normalizedName = name.Trim().ToLowerInvariant();
        return !normalizedName.Contains("indetermin", StringComparison.Ordinal)
            && !normalizedName.Contains("no identific", StringComparison.Ordinal)
            && !normalizedName.Contains("no encontr", StringComparison.Ordinal)
            && !normalizedName.Contains("no determin", StringComparison.Ordinal)
            && !normalizedName.Contains("desconocid", StringComparison.Ordinal)
            && !normalizedName.Contains("sin identificar", StringComparison.Ordinal);
    }

    private async Task<PlantIdentificationResult> CompleteMissingCareDataAsync(
        PlantIdentificationResult result,
        CancellationToken cancellationToken)
    {
        var sheet = result.FichaPlanta;
        var commonName = result.Planta;
        var scientificName = sheet?.NombreCientifico;
        if (sheet is null
            || (string.IsNullOrWhiteSpace(commonName) && string.IsNullOrWhiteSpace(scientificName)))
        {
            return result;
        }

        var missingCareData = string.IsNullOrWhiteSpace(sheet.TipoPlanta)
            || sheet.DemandaAgua == "desconocida"
            || string.IsNullOrWhiteSpace(sheet.LuzRecomendada)
            || string.IsNullOrWhiteSpace(sheet.SustratoRecomendado)
            || result.Advertencias.Length == 0;
        if (!missingCareData)
        {
            return result;
        }

        try
        {
            var completedResult = await plantImageAnalyzer.CompleteCareSheetAsync(
                result,
                cancellationToken);

            return completedResult with
            {
                Advertencias = completedResult.Advertencias
                    .Append("Los cuidados sugeridos por LM Studio son orientativos. Verificá la especie y corregí los datos antes de guardarlos.")
                    .Distinct(StringComparer.Ordinal)
                    .ToArray()
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "LM Studio no pudo completar los cuidados de la especie identificada.");
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "LM Studio agotó el tiempo al completar los cuidados.");
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "LM Studio devolvió una ficha de cuidados inválida.");
        }

        return result with
        {
            Advertencias = result.Advertencias
                .Append("LM Studio no pudo completar los cuidados; revisá la ficha y completá los campos manualmente.")
                .Distinct(StringComparer.Ordinal)
                .ToArray()
        };
    }

    /// <summary>Registra una nueva semilla para el usuario autenticado.</summary>
    [HttpPost("seeds")]
    [ProducesResponseType<SeedSheetDataDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<SeedSheetDataDto>> CreateSeed(
        [FromBody] CreateSeedRequest request,
        CancellationToken cancellationToken)
    {
        var commonName = request.CommonName?.Trim();
        if (string.IsNullOrWhiteSpace(commonName))
        {
            commonName = "Semilla sin identificar";
        }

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
            var created = await plantService.CreateSeedAsync(
                new CreateSeedCommand(
                    GetCurrentUserId(),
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

  
    [HttpPost("{id:guid}/tasks/{taskId:guid}/complete")]
    [ProducesResponseType<PlantTaskDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantTaskDto>> CompleteDiagnosisTask(
        Guid id,
        Guid taskId,
        CancellationToken cancellationToken)
    {
        try
        {
            var task = await plantService.CompleteDiagnosisTaskAsync(
                id,
                taskId,
                GetCurrentUserId(),
                cancellationToken);
            return task is null ? NotFound() : Ok(task);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo completar la tarea.",
                Detail = exception.Message
            });
        }
    }
    [HttpPost("{id:guid}/watering")]
    [ProducesResponseType<WateringResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WateringResultDto>> RecordWatering(
        Guid id,
        [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] WateringRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            var confirmed = await plantService.ConfirmSeedWateringAsync(id, GetCurrentUserId(), cancellationToken);
            return confirmed ? Ok(true) : NotFound(new { message = "Semilla no encontrada o sin autorización." });
        }

        if (request.Amount < 0
            || request.Amount.HasValue != !string.IsNullOrWhiteSpace(request.Unit)
            || (!request.Watered && (request.Amount.HasValue || !string.IsNullOrWhiteSpace(request.Unit))))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La cantidad de riego no es válida.",
                Detail = "La cantidad debe ser no negativa y debe informarse junto con su unidad."
            });
        }
        try
        {
            var result = await plantService.RecordWateringAsync(
                id,
                GetCurrentUserId(),
                request.TaskId,
                request.Watered,
                request.Amount,
                request.Unit,
                request.Notes,
                cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo registrar la revisión de humedad.",
                Detail = exception.Message
            });
        }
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
            var updated = await plantService.SetSeedlingMilestoneAsync(
                id,
                GetCurrentUserId(),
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


    public sealed class UploadSeedlingPhotoRequest
    {
        public IFormFile? Photo { get; set; }
    }

    public sealed class PlantDiagnosisPhotoRequest
    {
        public IFormFile? Photo { get; set; }
    }

    public sealed class CreatePlantFormRequest
    {
        public Guid? OwnerUserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CommonName { get; set; } = string.Empty;
        public string? ScientificName { get; set; }
        public string? Category { get; set; }
        public string LifecycleStage { get; set; } = "juvenile";
        public string? Environment { get; set; }
        public string? PotType { get; set; }
        public decimal? PotVolumeLiters { get; set; }
        public DateOnly? AcquiredAt { get; set; }
        public string? Notes { get; set; }
        public Guid LocationId { get; set; }
        public Guid? LocationAreaId { get; set; }
        public string? LocationName { get; set; }
        public IFormFile? Photo { get; set; }
        public string? IdentificationResult { get; set; }
    }

    public sealed class AnalyzePlantFormRequest
    {
        public IFormFile? Photo { get; set; }
        public string? SuggestedName { get; set; }
    }
    public sealed class CreateSeedRequest
    {
        public string? CommonName { get; set; }
        public string? ScientificName { get; set; }
        public Guid LocationId { get; set; }
        public Guid? LocationAreaId { get; set; }
        public string? LocationName { get; set; }
        public string? Environment { get; set; }
        public string? PotType { get; set; }
        public string? ImageUrl { get; set; }
        public DateOnly? AcquiredAt { get; set; }
        public string? Notes { get; set; }
        public int Quantity { get; set; } = 1;
    }

    public sealed class CreateTaskRequest
    {
        public string? ActionType { get; set; }
        public string? Title { get; set; }
        public string? Instructions { get; set; }
        public DateTimeOffset? DueAt { get; set; }
    }
    public sealed class WateringRequest
    {
        public Guid? TaskId { get; set; }
        public bool Watered { get; set; }
        public decimal? Amount { get; set; }
        public string? Unit { get; set; }
        public string? Notes { get; set; }
    }
    public sealed class SetMilestoneRequest
    {
        public bool Completed { get; set; }
    }
}
