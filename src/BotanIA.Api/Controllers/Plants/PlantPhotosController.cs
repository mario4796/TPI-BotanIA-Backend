using System.Text.Json;
using BotanIA.Api.Contracts.Plants;
using BotanIA.Application.Plans;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plants")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PlantPhotosController(
    IPlantPhotoService photoService,
    IPlantDiagnosisService diagnosisService,
    IPlantPhotoStorage plantPhotoStorage,
    IPlantImageNormalizer imageNormalizer,
    ILogger<PlantPhotosController> logger) : ControllerBase
{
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

    /// <summary>Archiva una foto sin eliminarla ni borrar su diagnóstico asociado.</summary>
    [HttpPatch("{id:guid}/photos/{photoId:guid}/archive")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ArchivePhoto(Guid id, Guid photoId, CancellationToken cancellationToken)
    {
        var archived = await photoService.ArchivePhotoAsync(id, photoId, User.GetUserId(), cancellationToken);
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
    public async Task<IActionResult> DeletePhoto(Guid id, Guid photoId, CancellationToken cancellationToken)
    {
        var deleted = await photoService.DeletePhotoAsync(id, photoId, User.GetUserId(), cancellationToken);
        return deleted
            ? NoContent()
            : NotFound(new ProblemDetails
            {
                Title = "Foto no encontrada",
                Detail = "No se encontró la foto para esta planta y usuario."
            });
    }

    /// <summary>Compara una foto actual con la foto original de la planta.</summary>
    [HttpPost("{id:guid}/diagnosis")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithMetadata)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithMetadata)]
    [ProducesResponseType<PlantComparisonDiagnosisDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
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
        if (PlantRequestHelper.ValidateDiagnosisImage(request.Photo) is { } imageError)
        {
            return BadRequest(imageError);
        }

        try
        {
            await using var upload = request.Photo!.OpenReadStream();
            await using var image = await imageNormalizer.NormalizeAsync(upload, cancellationToken);
            var result = await diagnosisService.DiagnoseByPhotoComparisonAsync(
                id,
                User.GetUserId(),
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
        catch (PlanLimitExceededException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, PlanProblemDetails.ForLimitExceeded(exception));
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

    /// <summary>Sube o actualiza la foto de perfil de una planta o plantín.</summary>
    [HttpPost("{id:guid}/photos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithPlantFields)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithPlantFields)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateProfilePhoto(
        Guid id,
        [FromForm] UploadSeedlingPhotoRequest request, // o renombralo a UploadPlantPhotoRequest si querés que sea más genérico
        CancellationToken cancellationToken)
    {
        if (PlantRequestHelper.ValidateRequiredImage(request.Photo) is { } imageError)
        {
            return BadRequest(imageError);
        }

        await using var upload = request.Photo!.OpenReadStream();
        try
        {
            await using var imageStream = await imageNormalizer.NormalizeAsync(upload, cancellationToken);
            var updated = await photoService.UpdateProfilePhotoAsync(
                id,
                User.GetUserId(),
                imageStream,
                "image/jpeg",
                cancellationToken);

            if (!updated)
            {
                return NotFound(new ProblemDetails
                {
                    Title = "Planta no encontrada",
                    Detail = $"No se encontró la planta con ID '{id}' para este usuario."
                });
            }

            return NoContent();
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
}
