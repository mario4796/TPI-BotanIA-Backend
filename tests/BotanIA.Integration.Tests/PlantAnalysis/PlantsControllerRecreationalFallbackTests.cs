using BotanIA.Api.Controllers;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Infrastructure.PlantAnalysis;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class PlantsControllerRecreationalFallbackTests
{
    [Fact]
    public async Task queAlNoIdentificarElModeloUsePlantNetYCompleteLosCuidados()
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
        Assert.Equal([1, 2, 3], imageAnalyzer.LastImage);
        Assert.Equal([1, 2, 3], speciesIdentifier.LastImage);
        Assert.Equal(1, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task queAlObtenerBajaConfianzaDelModeloUsePlantNet()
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
    public async Task queAlObtenerConfianzaMediaConserveLaIdentificacionDeLmStudioSinConsultarPlantNet()
    {
        var imageAnalyzer = new StubImageAnalyzer(IdentifiedPlant("Poto"));
        var speciesIdentifier = new StubSpeciesIdentifier(IdentifiedPlant("Geranio"));
        var controller = CreateController(imageAnalyzer, speciesIdentifier);

        var response = await Analyze(controller, "  Poto  ");

        var result = Assert.IsType<PlantIdentificationResult>(
            Assert.IsType<OkObjectResult>(response).Value);
        Assert.Equal("Poto", result.Planta);
        Assert.Equal(1, imageAnalyzer.AnalyzeCalls);
        Assert.Equal("Poto", imageAnalyzer.LastSuggestedName);
        Assert.Equal(0, speciesIdentifier.Calls);
        Assert.Equal(0, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task queAlReidentificarUsePlantNetAunqueLmStudioHayaIdentificadoLaPlanta()
    {
        var imageAnalyzer = new StubImageAnalyzer(IdentifiedPlant("Poto"));
        var speciesIdentifier = new StubSpeciesIdentifier(IdentifiedPlant("Monstera"));
        var controller = CreateController(imageAnalyzer, speciesIdentifier);

        var response = await Reidentify(controller);

        var result = Assert.IsType<PlantIdentificationResult>(
            Assert.IsType<OkObjectResult>(response).Value);
        Assert.Equal("Monstera", result.Planta);
        Assert.Equal(0, imageAnalyzer.AnalyzeCalls);
        Assert.Equal(1, speciesIdentifier.Calls);
        Assert.Equal("image/jpeg", speciesIdentifier.LastContentType);
        Assert.Equal([1, 2, 3], speciesIdentifier.LastImage);
        Assert.Equal(1, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task queCompleteLaFichaManualConElNombreIndicado()
    {
        var imageAnalyzer = new StubImageAnalyzer(UnidentifiedPlant());
        var controller = CreateController(imageAnalyzer, new StubSpeciesIdentifier(UnidentifiedPlant()));

        var response = await controller.CompleteSheet(
            new BotanIA.Api.Contracts.Plants.CompletePlantSheetRequest
            {
                CommonName = "  Tomate  ",
                ScientificName = " Solanum lycopersicum "
            },
            CancellationToken.None);

        var result = Assert.IsType<PlantIdentificationResult>(
            Assert.IsType<OkObjectResult>(response).Value);
        Assert.Equal("Tomate", result.Planta);
        Assert.Equal("Solanum lycopersicum", result.FichaPlanta?.NombreCientifico);
        Assert.Equal(1, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task queRechaceCompletarLaFichaManualSinNombreComun()
    {
        var imageAnalyzer = new StubImageAnalyzer(UnidentifiedPlant());
        var controller = CreateController(imageAnalyzer, new StubSpeciesIdentifier(UnidentifiedPlant()));

        var response = await controller.CompleteSheet(
            new BotanIA.Api.Contracts.Plants.CompletePlantSheetRequest { CommonName = " " },
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(response);
        Assert.Equal(0, imageAnalyzer.CareCompletionCalls);
    }

    [Fact]
    public async Task queAlNoIdentificarNingunProveedorDevuelvaOrientacionParaLaFotoSinCompletarCuidados()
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

    private static PlantAnalysisController CreateController(
        StubImageAnalyzer imageAnalyzer,
        StubSpeciesIdentifier speciesIdentifier) =>
        new(
            new PlantIdentificationWorkflowService(
                new StubImageNormalizer(),
                imageAnalyzer,
                speciesIdentifier,
                NullLogger<PlantIdentificationWorkflowService>.Instance),
            NullLogger<PlantAnalysisController>.Instance);

    private static Task<IActionResult> Analyze(PlantAnalysisController controller, string? suggestedName = null)
    {
        var photoStream = new MemoryStream([1, 2, 3]);
        var photo = new FormFile(photoStream, 0, photoStream.Length, "Photo", "plant.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

        return controller.Analyze(
            new BotanIA.Api.Contracts.Plants.AnalyzePlantFormRequest { Photo = photo, SuggestedName = suggestedName },
            CancellationToken.None);
    }

    private static Task<IActionResult> Reidentify(PlantAnalysisController controller)
    {
        var photoStream = new MemoryStream([1, 2, 3]);
        var photo = new FormFile(photoStream, 0, photoStream.Length, "Photo", "plant.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        return controller.Reidentify(
            new BotanIA.Api.Contracts.Plants.AnalyzePlantFormRequest { Photo = photo },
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
        public int AnalyzeCalls { get; private set; }
        public string? LastSuggestedName { get; private set; }
        public byte[]? LastImage { get; private set; }

        public Task<PlantIdentificationResult> AnalyzeAsync(
            Stream image,
            string contentType,
            string? suggestedName,
            CancellationToken cancellationToken)
        {
            AnalyzeCalls++;
            LastSuggestedName = suggestedName;
            using var imageCopy = new MemoryStream();
            image.CopyTo(imageCopy);
            LastImage = imageCopy.ToArray();
            return Task.FromResult(analysisResult);
        }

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
        public string? LastContentType { get; private set; }
        public byte[]? LastImage { get; private set; }

        public Task<PlantIdentificationResult> IdentifyAsync(
            Stream image,
            string contentType,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastContentType = contentType;
            using var imageCopy = new MemoryStream();
            image.CopyTo(imageCopy);
            LastImage = imageCopy.ToArray();
            return Task.FromResult(result);
        }
    }

    private sealed class StubImageNormalizer : IPlantImageNormalizer
    {
        public Task<Stream> NormalizeAsync(Stream image, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream>(new MemoryStream([1, 2, 3]));
    }
}
