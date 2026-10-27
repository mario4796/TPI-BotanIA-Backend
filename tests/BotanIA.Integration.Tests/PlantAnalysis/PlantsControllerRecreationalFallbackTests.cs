using BotanIA.Api.Controllers;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Infrastructure.PlantAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class PlantsControllerRecreationalFallbackTests
{
    [Fact]
    public async Task Analyze_WhenModelCannotIdentify_UsesPlantNetAndCompletesItsCareData()
    {
        var fallbackResult = IdentifiedPlant("Malvón");
        var imageAnalyzer = new StubImageAnalyzer(UnidentifiedPlant());
        var speciesIdentifier = new StubSpeciesIdentifier(fallbackResult);
        var controller = CreateController(imageAnalyzer, speciesIdentifier);

        var response = await Analyze(controller);

        var result = Assert.IsType<PlantIdentificationResult>(
            Assert.IsType<OkObjectResult>(response).Value);
        Assert.Equal("Malvón", result.Planta);
        Assert.Equal(1, speciesIdentifier.Calls);
        Assert.Equal(1, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task Analyze_WhenModelConfidenceIsLow_UsesPlantNetInsteadOfReturningAnUncertainGuess()
    {
        var imageAnalyzer = new StubImageAnalyzer(
            IdentifiedPlant("Malvón") with { Confianza = "baja" });
        var speciesIdentifier = new StubSpeciesIdentifier(IdentifiedPlant("Geranio"));
        var controller = CreateController(imageAnalyzer, speciesIdentifier);

        var response = await Analyze(controller);

        var result = Assert.IsType<PlantIdentificationResult>(
            Assert.IsType<OkObjectResult>(response).Value);
        Assert.Equal("Geranio", result.Planta);
        Assert.Equal(1, speciesIdentifier.Calls);
        Assert.Equal(1, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task Analyze_WhenNeitherProviderIdentifies_ReturnsPhotoGuidanceWithoutCareCompletion()
    {
        var imageAnalyzer = new StubImageAnalyzer(UnidentifiedPlant());
        var speciesIdentifier = new StubSpeciesIdentifier(UnidentifiedPlant());
        var controller = CreateController(imageAnalyzer, speciesIdentifier);

        var response = await Analyze(controller);

        var result = Assert.IsType<PlantIdentificationResult>(
            Assert.IsType<OkObjectResult>(response).Value);
        Assert.Null(result.Planta);
        Assert.Contains("otra foto", Assert.Single(result.Advertencias), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, speciesIdentifier.Calls);
        Assert.Equal(0, imageAnalyzer.CareCompletionCalls);
    }

    private static PlantsController CreateController(
        StubImageAnalyzer imageAnalyzer,
        StubSpeciesIdentifier speciesIdentifier) =>
        new(
            null!,
            imageAnalyzer,
            speciesIdentifier,
            null!,
            new StubImageNormalizer(),
            NullLogger<PlantsController>.Instance);

    private static Task<IActionResult> Analyze(PlantsController controller)
    {
        var photoStream = new MemoryStream([1, 2, 3]);
        var photo = new FormFile(photoStream, 0, photoStream.Length, "Photo", "plant.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        return controller.Analyze(
            new PlantsController.AnalyzePlantFormRequest { Photo = photo },
            CancellationToken.None);
    }

    private static PlantIdentificationResult UnidentifiedPlant() => new()
    {
        Planta = null,
        Confianza = "baja",
        Advertencias = ["Probá sacar otra foto con buena luz y desde otro ángulo."],
        FichaPlanta = new PlantCareSheet()
    };

    private static PlantIdentificationResult IdentifiedPlant(string name) => new()
    {
        Planta = name,
        Confianza = "media",
        Advertencias = ["Confirmá la especie antes de aplicar cuidados."],
        FichaPlanta = new PlantCareSheet
        {
            NombreCientifico = "Pelargonium",
            DemandaAgua = "desconocida"
        }
    };

    private sealed class StubImageAnalyzer(PlantIdentificationResult analysisResult) : IPlantImageAnalyzer
    {
        public int CareCompletionCalls { get; private set; }

        public Task<PlantIdentificationResult> AnalyzeAsync(
            Stream image,
            string contentType,
            string? suggestedName,
            CancellationToken cancellationToken) =>
            Task.FromResult(analysisResult);

        public Task<PlantIdentificationResult> AnalyzeDetailedAsync(
            Stream image,
            string contentType,
            string? suggestedName,
            CancellationToken cancellationToken) =>
            Task.FromResult(analysisResult);

        public Task<PlantIdentificationResult> CompleteCareSheetAsync(
            PlantIdentificationResult existingResult,
            CancellationToken cancellationToken)
        {
            CareCompletionCalls++;
            return Task.FromResult(existingResult);
        }

        public Task<PlantComparisonDiagnosisDto> ComparePlantPhotosAsync(
            Stream originalImage,
            string originalContentType,
            Stream currentImage,
            string currentContentType,
            string commonName,
            string scientificName,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class StubSpeciesIdentifier(PlantIdentificationResult result) : IPlantSpeciesIdentifier
    {
        public int Calls { get; private set; }

        public Task<PlantIdentificationResult> IdentifyAsync(
            Stream image,
            string contentType,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private sealed class StubImageNormalizer : IPlantImageNormalizer
    {
        public Task<Stream> NormalizeAsync(Stream image, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    }
}
