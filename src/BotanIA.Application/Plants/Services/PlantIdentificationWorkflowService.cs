using System.Text.Json;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.Extensions.Logging;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantIdentificationWorkflowService : IPlantIdentificationWorkflowService
{
    private readonly IPlantImageNormalizer _imageNormalizer;
    private readonly IPlantImageAnalyzer _plantImageAnalyzer;
    private readonly IPlantSpeciesIdentifier _plantSpeciesIdentifier;
    private readonly ILogger<PlantIdentificationWorkflowService> _logger;

    public PlantIdentificationWorkflowService(
        IPlantImageNormalizer imageNormalizer,
        IPlantImageAnalyzer plantImageAnalyzer,
        IPlantSpeciesIdentifier plantSpeciesIdentifier,
        ILogger<PlantIdentificationWorkflowService> logger)
    {
        _imageNormalizer = imageNormalizer;
        _plantImageAnalyzer = plantImageAnalyzer;
        _plantSpeciesIdentifier = plantSpeciesIdentifier;
        _logger = logger;
    }

    public async Task<PlantIdentificationResult> AnalyzeImageAsync(
        Stream imageStream,
        string contentType,
        string? suggestedName,
        bool detailed,
        CancellationToken cancellationToken = default)
    {
        var normalizedName = string.IsNullOrWhiteSpace(suggestedName) ? null : suggestedName.Trim();
        await using var image = await _imageNormalizer.NormalizeAsync(imageStream, cancellationToken);

        if (detailed)
        {
            var result = await _plantSpeciesIdentifier.IdentifyAsync(
                image,
                "image/jpeg",
                cancellationToken);

            if (HasPlantIdentification(result))
            {
                result = await CompleteMissingCareDataAsync(result, cancellationToken);
            }

            return result;
        }
        else
        {
            var result = await _plantImageAnalyzer.AnalyzeAsync(
                image,
                "image/jpeg",
                normalizedName,
                cancellationToken);

            if (!HasPlantIdentification(result)
                || string.Equals(result.Confianza, "baja", StringComparison.OrdinalIgnoreCase))
            {
                _logger.LogInformation(
                    "LM Studio no identificó la planta con suficiente confianza; se intentará identificarla con Pl@ntNet.");
                image.Position = 0;
                result = await _plantSpeciesIdentifier.IdentifyAsync(
                    image,
                    "image/jpeg",
                    cancellationToken);

                if (HasPlantIdentification(result))
                {
                    result = await CompleteMissingCareDataAsync(result, cancellationToken);
                }
            }

            return result;
        }
    }

    public Task<PlantIdentificationResult> CompleteManualSheetAsync(
        string commonName,
        string? scientificName,
        CancellationToken cancellationToken = default)
    {
        var result = new PlantIdentificationResult
        {
            Planta = commonName.Trim(),
            Confianza = "media",
            Advertencias = [],
            FichaPlanta = new PlantCareSheet
            {
                NombreCientifico = string.IsNullOrWhiteSpace(scientificName) ? null : scientificName.Trim(),
                DemandaAgua = "desconocida"
            }
        };

        return CompleteMissingCareDataAsync(result, cancellationToken);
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
            || string.IsNullOrWhiteSpace(sheet.NombreCientifico)
            || sheet.DemandaAgua == "desconocida"
            || string.IsNullOrWhiteSpace(sheet.LuzRecomendada)
            || string.IsNullOrWhiteSpace(sheet.HumedadSueloRecomendada)
            || string.IsNullOrWhiteSpace(sheet.TemperaturaAmbienteRecomendada)
            || string.IsNullOrWhiteSpace(sheet.HumedadAmbienteRecomendada)
            || string.IsNullOrWhiteSpace(sheet.SustratoRecomendado)
            || result.Advertencias.Length == 0;
        if (!missingCareData)
        {
            return result;
        }

        try
        {
            var completedResult = await _plantImageAnalyzer.CompleteCareSheetAsync(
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
            _logger.LogWarning(exception, "LM Studio no pudo completar los cuidados de la especie identificada.");
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "LM Studio agotó el tiempo al completar los cuidados.");
        }
        catch (JsonException exception)
        {
            _logger.LogWarning(exception, "LM Studio devolvió una ficha de cuidados inválida.");
        }

        return result with
        {
            Advertencias = result.Advertencias
                .Append("LM Studio no pudo completar los cuidados; revisá la ficha y completá los campos manualmente.")
                .Distinct(StringComparer.Ordinal)
                .ToArray()
        };
    }
}
