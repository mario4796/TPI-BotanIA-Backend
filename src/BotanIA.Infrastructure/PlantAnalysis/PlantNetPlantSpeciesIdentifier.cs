using BotanIA.Application.ApiUsage;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json;

namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class PlantNetPlantSpeciesIdentifier(
    HttpClient httpClient,
    IOptions<PlantNetOptions> options,
    ILogger<PlantNetPlantSpeciesIdentifier> logger,
    IApiUsageTracker usageTracker) : IPlantSpeciesIdentifier
{
    private readonly PlantNetOptions _options = options.Value;

    public async Task<PlantIdentificationResult> IdentifyAsync(
        Stream image,
        string contentType,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new HttpRequestException(
                "Pl@ntNet no está configurado. Falta PlantNet:ApiKey en User Secrets.");
        }

        if (contentType is not ("image/jpeg" or "image/png"))
        {
            throw new ArgumentException(
                "Pl@ntNet acepta imágenes JPG o PNG. Seleccioná una imagen en uno de esos formatos para regenerar la ficha.");
        }

        using var content = new MultipartFormDataContent();
        using var imageContent = new StreamContent(image);
        imageContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        content.Add(imageContent, "images", contentType == "image/png" ? "plant.png" : "plant.jpg");
        content.Add(new StringContent("auto"), "organs");

        var requestUri = $"v2/identify/all?api-key={Uri.EscapeDataString(_options.ApiKey)}&lang=es&nb-results=1";
        using var response = await httpClient.PostAsync(requestUri, content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    "Pl@ntNet rechazó la clave de API configurada.",
                HttpStatusCode.TooManyRequests =>
                    "Pl@ntNet alcanzó el límite de consultas. Esperá un momento y volvé a intentar.",
                _ => $"Pl@ntNet respondió con HTTP {(int)response.StatusCode}."
            };

            throw new HttpRequestException(message, null, response.StatusCode);
        }

        await usageTracker.RegisterUsageAsync("PlantNet", cancellationToken);

        using var responseJson = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);

        var root = responseJson.RootElement;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array)
        {
            throw new JsonException("Pl@ntNet devolvió una respuesta de identificación inválida.");
        }

        var firstResult = results.EnumerateArray().FirstOrDefault();
        if (firstResult.ValueKind != JsonValueKind.Object
            || !firstResult.TryGetProperty("species", out var species)
            || species.ValueKind != JsonValueKind.Object)
        {
            logger.LogInformation("Pl@ntNet no encontró especies candidatas para la imagen.");
            return UnableToIdentify();
        }

        var scientificName = ReadString(species, "scientificNameWithoutAuthor")
            ?? ReadString(species, "scientificName");
        var commonName = ReadFirstString(species, "commonNames");
        var score = firstResult.TryGetProperty("score", out var scoreElement)
            && scoreElement.ValueKind == JsonValueKind.Number
                ? scoreElement.GetDouble()
                : 0;

        if (string.IsNullOrWhiteSpace(scientificName) && string.IsNullOrWhiteSpace(commonName))
        {
            logger.LogWarning("Pl@ntNet devolvió una especie candidata sin nombre científico ni común.");
            return UnableToIdentify();
        }

        var confidence = score >= 0.8 ? "alta" : score >= 0.6 ? "media" : "baja";
        logger.LogInformation(
            "Pl@ntNet identificó {PlantName} con score {Score:P0}.",
            scientificName ?? commonName,
            score);
        var warnings = score < 0.6
            ? new[] { "Pl@ntNet encontró una coincidencia poco confiable; confirmá o corregí la especie antes de tomar los cuidados como válidos." }
            : Array.Empty<string>();

        return new PlantIdentificationResult
        {
            Planta = commonName ?? scientificName,
            Confianza = confidence,
            Habito = null,
            DiagnosticoVisual = $"Pl@ntNet identificó {scientificName ?? commonName} ({score:P0} de coincidencia). El servicio no proporciona datos de cuidados.",
            Advertencias = warnings,
            FichaPlanta = new PlantCareSheet
            {
                NombreCientifico = scientificName,
                TipoPlanta = null,
                DemandaAgua = "desconocida",
                LuzRecomendada = null,
                SustratoRecomendado = null,
                CriterioRiego = "Comprobar la humedad del sustrato antes de regar."
            }
        };
    }

    private static PlantIdentificationResult UnableToIdentify() => new()
    {
        Planta = null,
        Confianza = "baja",
        DiagnosticoVisual = "No se distinguieron rasgos suficientes para reconocer la planta en esta foto.",
        Advertencias = ["Probá sacar otra foto con la planta enfocada, buena luz y desde otro ángulo."],
        FichaPlanta = new PlantCareSheet
        {
            DemandaAgua = "desconocida",
            CriterioRiego = null
        }
    };

    private static string? ReadString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var value)
        && value.ValueKind == JsonValueKind.String
            ? NullIfWhiteSpace(value.GetString())
            : null;

    private static string? ReadFirstString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var values)
            || values.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return values.EnumerateArray()
            .Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => NullIfWhiteSpace(value.GetString()))
            .FirstOrDefault(value => value is not null);
    }

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
