using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

internal static class PlantRequestHelper
{
    internal const long MaxImageSizeBytes = 12 * 1024 * 1024;
    internal const long FormLimitWithMetadata = MaxImageSizeBytes + 64 * 1024;
    internal const long FormLimitWithPlantFields = MaxImageSizeBytes + 128 * 1024;
    internal const int MaxSuggestedNameLength = 200;

    private static readonly HashSet<string> AllowedContentTypes =
        ["image/jpeg", "image/png", "image/webp"];

    internal static Guid GetUserId(this ClaimsPrincipal user)
    {
        var userIdValue = user.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? user.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                          ?? user.FindFirst("sub")?.Value;

        if (string.IsNullOrEmpty(userIdValue) || !Guid.TryParse(userIdValue, out var userId))
        {
            throw new UnauthorizedAccessException("El token no contiene un identificador de usuario válido.");
        }

        return userId;
    }

    internal static ProblemDetails? ValidateOptionalImage(IFormFile? photo)
    {
        if (photo is null)
        {
            return null;
        }

        if (photo.Length == 0
            || photo.Length > MaxImageSizeBytes
            || !AllowedContentTypes.Contains(photo.ContentType))
        {
            return new ProblemDetails
            {
                Title = "La imagen no es válida.",
                Detail = "Seleccioná una imagen JPG, PNG o WEBP de hasta 12 MB."
            };
        }

        return null;
    }

    internal static ProblemDetails? ValidateDiagnosisImage(IFormFile? photo)
    {
        if (photo is null || photo.Length == 0)
        {
            return new ProblemDetails
            {
                Title = "Falta la foto actual.",
                Detail = "Seleccioná una foto reciente de la planta para compararla con la original."
            };
        }

        if (photo.Length > MaxImageSizeBytes || !AllowedContentTypes.Contains(photo.ContentType))
        {
            return new ProblemDetails
            {
                Title = "La foto no es válida.",
                Detail = "Seleccioná una imagen JPG, PNG o WEBP de hasta 12 MB."
            };
        }

        return null;
    }

    internal static ProblemDetails? ValidateRequiredImage(IFormFile? photo, bool requireJpgOrPng = false)
    {
        if (photo is null || photo.Length == 0)
        {
            return new ProblemDetails
            {
                Title = "Falta la imagen.",
                Detail = "Seleccioná una imagen JPG, PNG o WEBP de hasta 12 MB."
            };
        }

        if (photo.Length > MaxImageSizeBytes)
        {
            return new ProblemDetails
            {
                Title = "La imagen es demasiado grande.",
                Detail = "El tamaño máximo permitido es 12 MB."
            };
        }

        if (!AllowedContentTypes.Contains(photo.ContentType))
        {
            return new ProblemDetails
            {
                Title = "Formato de imagen no compatible.",
                Detail = "Los formatos permitidos son JPG, PNG y WEBP."
            };
        }

        if (requireJpgOrPng && photo.ContentType is not ("image/jpeg" or "image/png"))
        {
            return new ProblemDetails
            {
                Title = "Formato no compatible con Pl@ntNet.",
                Detail = "Para regenerar la ficha, seleccioná una imagen JPG o PNG."
            };
        }

        return null;
    }
}
