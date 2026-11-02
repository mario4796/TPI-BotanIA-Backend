using System.Net;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Infrastructure.PlantAnalysis;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class LmStudioPlantImageAnalyzerTests
{
    [Fact]
    public async Task queAlCompararFotosLimiteLaSalidaEInterpreteElDiagnostico()
    {
        string? comparisonRequest = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"key":"vision-model","loaded_instances":[{"id":"vision-model"}]}]}""");
            }

            comparisonRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"output":[{"type":"message","content":"{\"healthStatus\":\"recovering\",\"confidence\":0.9,\"summary\":\"Aparecen hojas verdes nuevas; persisten daños en hojas antiguas.\",\"visibleChanges\":[\"Hay más tejido verde que en la foto anterior.\"],\"possibleIssues\":[],\"recommendations\":[\"Mantené los cuidados actuales y observá los brotes nuevos.\"]}"}]}""");
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:1234/")
        };
        var analyzer = CreateAnalyzer(client, client);
        using var originalImage = new MemoryStream([1, 2, 3]);
        using var currentImage = new MemoryStream([4, 5, 6]);

        var diagnosis = await analyzer.ComparePlantPhotosAsync(
            originalImage,
            "image/jpeg",
            currentImage,
            "image/png",
            "Mi planta",
            "Nombre científico",
            CancellationToken.None);

        Assert.Equal("recovering", diagnosis.HealthStatus);
        Assert.Equal(0.9m, diagnosis.Confidence);
        Assert.Single(diagnosis.VisibleChanges);
        Assert.Single(diagnosis.Recommendations);

        using var requestJson = JsonDocument.Parse(
            comparisonRequest ?? throw new InvalidOperationException("LM Studio no recibió la comparación."));
        var requestRoot = requestJson.RootElement;
        Assert.Equal("vision-model", requestRoot.GetProperty("model").GetString());
        Assert.Equal(280, requestRoot.GetProperty("max_output_tokens").GetInt32());
        Assert.Equal("Planta: Mi planta. Nombre científico: Nombre científico.",
            requestRoot.GetProperty("input")[0].GetProperty("content").GetString());
        Assert.Equal("Imagen 1: foto de referencia anterior.",
            requestRoot.GetProperty("input")[1].GetProperty("content").GetString());
        Assert.Equal("data:image/jpeg;base64,AQID",
            requestRoot.GetProperty("input")[2].GetProperty("data_url").GetString());
        Assert.Equal("Imagen 2: foto actual para comparar con la imagen 1.",
            requestRoot.GetProperty("input")[3].GetProperty("content").GetString());
        Assert.Equal("data:image/jpeg;base64,BAUG",
            requestRoot.GetProperty("input")[4].GetProperty("data_url").GetString());
        Assert.Contains("como máximo 2 elementos por lista", requestRoot.GetProperty("system_prompt").GetString());
        Assert.Contains("Más hojas nuevas o verdes, o menos daño que antes, indica \"recovering\"",
            requestRoot.GetProperty("system_prompt").GetString());
        Assert.Contains("no digas que falta una foto ni que no hay referencia",
            requestRoot.GetProperty("system_prompt").GetString());
    }

    [Fact]
    public async Task queAlCompletarLaFichaRelleneLosCamposFaltantesYConserveLosValoresDeLaApi()
    {
        string? completionRequest = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"key":"vision-model","loaded_instances":[{"id":"vision-model"}]}]}""");
            }

            completionRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"output":[{"type":"message","content":"{\"fichaPlanta\":{\"tipoPlanta\":\"Sugerido por IA\",\"demandaAgua\":\"baja\",\"luzRecomendada\":\"Luz indirecta\",\"sustratoRecomendado\":\"Mezcla drenante\",\"criterioRiego\":\"Regar solo cuando el sustrato se seque\"},\"advertencias\":[\"Evitar el encharcamiento\"]}"}]}""");
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:1234/")
        };
        var analyzer = CreateAnalyzer(client, client);
        var result = new PlantIdentificationResult
        {
            Planta = "Lengua de suegra",
            Confianza = "baja",
            Advertencias = ["Confirmar la especie"],
            FichaPlanta = new PlantCareSheet
            {
                NombreCientifico = "Dracaena hyacinthoides",
                TipoPlanta = "API confirmó este tipo",
                DemandaAgua = "desconocida",
                LuzRecomendada = null,
                SustratoRecomendado = null,
                CriterioRiego = "Comprobar la humedad del sustrato antes de regar."
            }
        };

        var completed = await analyzer.CompleteCareSheetAsync(result, CancellationToken.None);

        Assert.NotNull(completed.FichaPlanta);
        Assert.Equal("API confirmó este tipo", completed.FichaPlanta.TipoPlanta);
        Assert.Equal("baja", completed.FichaPlanta.DemandaAgua);
        Assert.Equal("Luz indirecta", completed.FichaPlanta.LuzRecomendada);
        Assert.Equal("Mezcla drenante", completed.FichaPlanta.SustratoRecomendado);
        Assert.Equal("Comprobar la humedad del sustrato antes de regar.", completed.FichaPlanta.CriterioRiego);
        Assert.Equal(new[] { "Confirmar la especie", "Evitar el encharcamiento" }, completed.Advertencias);

        var serializedRequest = completionRequest
            ?? throw new InvalidOperationException("LM Studio no recibió la solicitud de cuidados.");
        using var requestJson = JsonDocument.Parse(serializedRequest);
        var promptData = requestJson.RootElement
            .GetProperty("input")[0]
            .GetProperty("content")
            .GetString();
        Assert.NotNull(promptData);
        Assert.Contains("Dracaena hyacinthoides", promptData);
        Assert.Contains("Lengua de suegra", promptData);
        Assert.Contains("identificationConfidence", serializedRequest);
        Assert.Contains("missingFields", serializedRequest);
    }

    [Fact]
    public async Task queAlFallarLaCargaDelModeloPrincipalUseElModeloAlternativoConfigurado()
    {
        string? primaryLoadRequest = null;
        string? localLoadRequest = null;
        string? localAnalysisRequest = null;
        var primaryHandler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"key":"desktop-large-model","loaded_instances":[]}]}""");
            }

            primaryLoadRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"error":"Device not reachable"}""",
                HttpStatusCode.NotFound);
        });
        var localHandler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"key":"local-small-model","loaded_instances":[]}]}""");
            }

            if (request.RequestUri?.AbsolutePath == "/api/v1/models/load")
            {
                localLoadRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                return JsonResponse("""{"instance_id":"local-small-instance"}""");
            }

            localAnalysisRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"output":[{"type":"message","content":"{\"planta\":\"Poto\",\"confianza\":\"media\",\"advertencias\":[],\"habito\":\"Trepadora\",\"diagnosticoVisual\":\"Hojas verdes\",\"fichaPlanta\":{\"nombreCientifico\":\"Epipremnum aureum\",\"tipoPlanta\":\"Trepadora\",\"demandaAgua\":\"media\",\"luzRecomendada\":\"Luz indirecta\",\"sustratoRecomendado\":\"Drenante\",\"criterioRiego\":\"Comprobar la humedad del sustrato antes de regar.\"}}"}]}""");
        });
        using var primaryClient = new HttpClient(primaryHandler)
        {
            BaseAddress = new Uri("http://localhost:1234/v1/")
        };
        using var localClient = new HttpClient(localHandler)
        {
            BaseAddress = new Uri("http://localhost:1234/v1/")
        };
        var analyzer = CreateAnalyzer(
            primaryClient,
            localClient,
            primaryModelId: "desktop-large-model",
            fallbackModelId: "local-small-model");
        using var image = new MemoryStream([1, 2, 3]);

        var result = await analyzer.AnalyzeAsync(image, "image/jpeg", null, CancellationToken.None);

        Assert.Equal("Poto", result.Planta);
        Assert.NotNull(primaryLoadRequest);
        using var primaryLoadJson = JsonDocument.Parse(primaryLoadRequest);
        Assert.Equal("desktop-large-model", primaryLoadJson.RootElement.GetProperty("model").GetString());
        Assert.NotNull(localLoadRequest);
        using var localLoadJson = JsonDocument.Parse(localLoadRequest);
        Assert.Equal("local-small-model", localLoadJson.RootElement.GetProperty("model").GetString());
        Assert.NotNull(localAnalysisRequest);
        using var requestJson = JsonDocument.Parse(localAnalysisRequest);
        Assert.Equal("local-small-instance", requestJson.RootElement.GetProperty("model").GetString());
    }

    [Fact]
    public async Task queAlAnalizarUnaImagenCargueAutomaticamenteElModeloPrincipalConfigurado()
    {
        string? primaryLoadRequest = null;
        string? analysisRequest = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"key":"desktop-large-model","loaded_instances":[]}]}""");
            }

            if (request.RequestUri?.AbsolutePath == "/api/v1/models/load")
            {
                primaryLoadRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
                return JsonResponse("""{"instance_id":"desktop-large-instance"}""");
            }

            analysisRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"output":[{"type":"message","content":"{\"planta\":\"Poto\",\"confianza\":\"media\",\"advertencias\":[],\"habito\":\"Trepadora\",\"diagnosticoVisual\":\"Hojas verdes\",\"fichaPlanta\":{\"nombreCientifico\":\"Epipremnum aureum\",\"tipoPlanta\":\"Trepadora\",\"demandaAgua\":\"media\",\"luzRecomendada\":\"Luz indirecta\",\"sustratoRecomendado\":\"Drenante\",\"criterioRiego\":\"Comprobar la humedad del sustrato antes de regar.\"}}"}]}""");
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:1234/v1/")
        };
        var analyzer = CreateAnalyzer(
            client,
            client,
            primaryModelId: "desktop-large-model",
            fallbackModelId: "local-small-model");
        using var image = new MemoryStream([1, 2, 3]);

        await analyzer.AnalyzeAsync(image, "image/jpeg", null, CancellationToken.None);

        Assert.NotNull(primaryLoadRequest);
        using var loadJson = JsonDocument.Parse(primaryLoadRequest);
        Assert.Equal("desktop-large-model", loadJson.RootElement.GetProperty("model").GetString());
        Assert.NotNull(analysisRequest);
        using var requestJson = JsonDocument.Parse(analysisRequest);
        Assert.Equal("desktop-large-instance", requestJson.RootElement.GetProperty("model").GetString());
    }

    private static LmStudioPlantImageAnalyzer CreateAnalyzer(
        HttpClient primaryClient,
        HttpClient localClient,
        string primaryModelId = "vision-model",
        string fallbackModelId = "local-small-model") =>
        new(
            primaryClient,
            new PassthroughImageNormalizer(),
            new StubHttpClientFactory(localClient),
            NullLogger<LmStudioPlantImageAnalyzer>.Instance,
            Options.Create(new LmStudioOptions
            {
                PrimaryModelId = primaryModelId,
                FallbackModelId = fallbackModelId
            }));

    private static HttpResponseMessage JsonResponse(string json, HttpStatusCode statusCode = HttpStatusCode.OK) => new(statusCode)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json")
    };

    private sealed class PassthroughImageNormalizer : IPlantImageNormalizer
    {
        public async Task<Stream> NormalizeAsync(
            Stream image,
            CancellationToken cancellationToken = default)
        {
            var output = new MemoryStream();
            await image.CopyToAsync(output, cancellationToken);
            output.Position = 0;
            return output;
        }
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => send(request, cancellationToken);
    }

    private sealed class StubHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }
}
