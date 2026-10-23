using System.Net;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Infrastructure.PlantAnalysis;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class LmStudioPlantImageAnalyzerTests
{
    [Fact]
    public async Task ComparePlantPhotosAsync_UsesCompactOutputBudgetAndParsesDiagnosis()
    {
        string? comparisonRequest = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"loaded_instances":[{"id":"vision-model","remaining_ttl_seconds":null}]}]}""");
            }

            comparisonRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"output":[{"type":"message","content":"{\"healthStatus\":\"recovering\",\"confidence\":0.9,\"summary\":\"Aparecen hojas verdes nuevas; persisten daños en hojas antiguas.\",\"visibleChanges\":[\"Hay más tejido verde que en la foto anterior.\"],\"possibleIssues\":[],\"recommendations\":[\"Mantené los cuidados actuales y observá los brotes nuevos.\"]}"}]}""");
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:1234/")
        };
        var analyzer = new LmStudioPlantImageAnalyzer(client, new PassthroughImageNormalizer());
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
    public async Task CompleteCareSheetAsync_FillsMissingFieldsAndPreservesApiValues()
    {
        string? completionRequest = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/v1/models")
            {
                return JsonResponse(
                    """{"models":[{"loaded_instances":[{"id":"vision-model","remaining_ttl_seconds":null}]}]}""");
            }

            completionRequest = await request.Content!.ReadAsStringAsync(cancellationToken);
            return JsonResponse(
                """{"output":[{"type":"message","content":"{\"fichaPlanta\":{\"tipoPlanta\":\"Sugerido por IA\",\"demandaAgua\":\"baja\",\"luzRecomendada\":\"Luz indirecta\",\"sustratoRecomendado\":\"Mezcla drenante\",\"criterioRiego\":\"Regar solo cuando el sustrato se seque\"},\"advertencias\":[\"Evitar el encharcamiento\"]}"}]}""");
        });
        using var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:1234/")
        };
        var analyzer = new LmStudioPlantImageAnalyzer(client, new PassthroughImageNormalizer());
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

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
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
}
