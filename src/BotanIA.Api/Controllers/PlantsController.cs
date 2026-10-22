using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using BotanIA.Application.Plants;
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
    IPlantPhotoStorage plantPhotoStorage,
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
        CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        var plants = await plantService.GetCatalogAsync(userId, cancellationToken);
        return Ok(plants);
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

        await using var image = request.Photo?.OpenReadStream();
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
            request.LocationName,
            image,
            request.Photo?.ContentType);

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
        await using var imageStream = photo.OpenReadStream();

        var updatedSheet = await plantService.UploadSeedlingPhotoAsync(
            id,
            userId,
            imageStream,
            photo.ContentType,
            cancellationToken
        );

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

        try
        {
            await using var image = photo.OpenReadStream();
            var normalizedName = string.IsNullOrWhiteSpace(suggestedName) ? null : suggestedName;
            var result = detailed
                ? await plantImageAnalyzer.AnalyzeDetailedAsync(
                    image,
                    photo.ContentType,
                    normalizedName,
                    cancellationToken)
                : await plantImageAnalyzer.AnalyzeAsync(
                    image,
                    photo.ContentType,
                    normalizedName,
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

    public sealed class UploadSeedlingPhotoRequest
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
        public string? LocationName { get; set; }
        public IFormFile? Photo { get; set; }
    }

    public sealed class AnalyzePlantFormRequest
    {
        public IFormFile? Photo { get; set; }
        public string? SuggestedName { get; set; }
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

    public sealed class CreateSeedRequest
    {
        public string? CommonName { get; set; }
        public string? ScientificName { get; set; }
        public string? LocationName { get; set; }
        public string? Environment { get; set; }
        public string? PotType { get; set; }
        public string? ImageUrl { get; set; }
        public DateOnly? AcquiredAt { get; set; }
        public string? Notes { get; set; }
        public int Quantity { get; set; } = 1;
    }
}
