using System.Net;
using System.Text;
using System.Text.Json;
using BotanIA.Application.ApiUsage;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Infrastructure.PlantAnalysis;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class PlantNetPlantSpeciesIdentifierTests
{
    [Fact]
    public async Task queAlIdentificarUnaPlantaEnvieLaImagenYMapeeLaEspecieConAltaConfianza()
    {
        string? requestUri = null;
        string? imageFileName = null;
        string? organs = null;
        string? imageContentType = null;
        byte[]? sentImage = null;
        var handler = new StubHttpMessageHandler(async (request, cancellationToken) =>
        {
            requestUri = request.RequestUri?.ToString();
            foreach (var part in (MultipartFormDataContent)request.Content!)
            {
                var name = part.Headers.ContentDisposition?.Name?.Trim('"');
                if (name == "images")
                {
                    imageFileName = part.Headers.ContentDisposition?.FileName?.Trim('"');
                    imageContentType = part.Headers.ContentType?.MediaType;
                    sentImage = await part.ReadAsByteArrayAsync(cancellationToken);
                }
                else if (name == "organs")
                {
                    organs = await part.ReadAsStringAsync(cancellationToken);
                }
            }

            return JsonResponse(
                """{"results":[{"score":0.92,"species":{"scientificNameWithoutAuthor":"Epipremnum aureum","scientificName":"Epipremnum aureum (L.)","commonNames":["Poto","Potus"]}}]}""");
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://plantnet.test/") };
        var identifier = CreateIdentifier(client);
        using var image = new MemoryStream([1, 2, 3]);

        var result = await identifier.IdentifyAsync(image, "image/jpeg", CancellationToken.None);

        Assert.Equal("Poto", result.Planta);
        Assert.Equal("alta", result.Confianza);
        Assert.Equal("Epipremnum aureum", result.FichaPlanta?.NombreCientifico);
        Assert.Equal("desconocida", result.FichaPlanta?.DemandaAgua);
        Assert.Equal("Comprobar la humedad del sustrato antes de regar.", result.FichaPlanta?.CriterioRiego);
        Assert.Empty(result.Advertencias);
        Assert.NotNull(requestUri);
        var uri = new Uri(requestUri);
        Assert.Equal("/v2/identify/all", uri.AbsolutePath);
        Assert.Equal(
            "api-key=test key&lang=es&nb-results=1",
            Uri.UnescapeDataString(uri.Query.TrimStart('?')));
        Assert.Equal("plant.jpg", imageFileName);
        Assert.Equal("image/jpeg", imageContentType);
        Assert.Equal([1, 2, 3], sentImage);
        Assert.Equal("auto", organs);
    }

    [Theory]
    [InlineData(0.8, "alta")]
    [InlineData(0.6, "media")]
    [InlineData(0.59, "baja")]
    [InlineData(0.0, "baja")]
    public async Task queAlMapearLaConfianzaUseLosUmbralesDePlantNet(double score, string expectedConfidence)
    {
        var responseJson = JsonSerializer.Serialize(new
        {
            results = new[]
            {
                new
                {
                    score,
                    species = new
                    {
                        scientificNameWithoutAuthor = "Rosa",
                        commonNames = Array.Empty<string>()
                    }
                }
            }
        });
        var handler = new StubHttpMessageHandler((_, _) =>
            Task.FromResult(JsonResponse(responseJson)));
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://plantnet.test/") };
        var identifier = CreateIdentifier(client);
        using var image = new MemoryStream([1]);

        var result = await identifier.IdentifyAsync(image, "image/png", CancellationToken.None);

        Assert.Equal(expectedConfidence, result.Confianza);
        Assert.Equal("Rosa", result.Planta);
        Assert.Equal(score < 0.6, result.Advertencias.Length > 0);
    }

    [Fact]
    public async Task queAlNoEncontrarEspeciesDevuelvaUnaOrientacionSinIdentificacion()
    {
        var identifier = CreateIdentifier(RespondingWith("""{"results":[]}"""));
        using var image = new MemoryStream([1]);

        var result = await identifier.IdentifyAsync(image, "image/jpeg", CancellationToken.None);

        Assert.Null(result.Planta);
        Assert.Equal("baja", result.Confianza);
        Assert.Contains("otra foto", Assert.Single(result.Advertencias), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task queAlNoTenerClaveDeApiFalleSinEnviarLaSolicitud()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new InvalidOperationException("No se esperaba una solicitud sin API key."));
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://plantnet.test/") };
        var identifier = CreateIdentifier(client, apiKey: " ");
        using var image = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => identifier.IdentifyAsync(image, "image/jpeg", CancellationToken.None));

        Assert.Contains("no está configurado", exception.Message);
    }

    [Fact]
    public async Task queAlUsarUnFormatoNoCompatibleRechaceLaImagenAntesDeEnviarLaSolicitud()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
            throw new InvalidOperationException("No se esperaba una solicitud con formato inválido."));
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://plantnet.test/") };
        var identifier = CreateIdentifier(client);
        using var image = new MemoryStream([1]);

        await Assert.ThrowsAsync<ArgumentException>(
            () => identifier.IdentifyAsync(image, "image/webp", CancellationToken.None));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "clave de API")]
    [InlineData(HttpStatusCode.TooManyRequests, "límite de consultas")]
    public async Task queAlRechazarPlantNetPropagueUnErrorExplicativo(
        HttpStatusCode statusCode,
        string expectedMessage)
    {
        var identifier = CreateIdentifier(RespondingWith("{}", statusCode));
        using var image = new MemoryStream([1]);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(
            () => identifier.IdentifyAsync(image, "image/jpeg", CancellationToken.None));

        Assert.Equal(statusCode, exception.StatusCode);
        Assert.Contains(expectedMessage, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task queAnteUnaRespuestaDePlantNetInvalidaLanceUnErrorDeJson()
    {
        var identifier = CreateIdentifier(RespondingWith("""{"results":{}}"""));
        using var image = new MemoryStream([1]);

        await Assert.ThrowsAsync<JsonException>(
            () => identifier.IdentifyAsync(image, "image/jpeg", CancellationToken.None));
    }

    private static PlantNetPlantSpeciesIdentifier CreateIdentifier(
        HttpClient client,
        string apiKey = "test key") =>
        new(
            client,
            Options.Create(new PlantNetOptions { ApiKey = apiKey }),
            NullLogger<PlantNetPlantSpeciesIdentifier>.Instance,
            UsageTracker());

    private static IApiUsageTracker UsageTracker()
    {
        var tracker = new Mock<IApiUsageTracker>(MockBehavior.Strict);
        tracker
            .Setup(item => item.RegisterUsageAsync(
                "PlantNet",
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return tracker.Object;
    }

    private static HttpClient RespondingWith(string json, HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(new StubHttpMessageHandler((_, _) => Task.FromResult(JsonResponse(json, statusCode))))
        {
            BaseAddress = new Uri("https://plantnet.test/")
        };

    private static HttpResponseMessage JsonResponse(
        string json,
        HttpStatusCode statusCode = HttpStatusCode.OK) =>
        new(statusCode) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => send(request, cancellationToken);
    }
}
