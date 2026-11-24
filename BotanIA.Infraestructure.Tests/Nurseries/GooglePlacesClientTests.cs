using System.Net;
using BotanIA.Application.ApiUsage;
using BotanIA.Application.Nurseries;
using BotanIA.Infrastructure.Nurseries;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Infraestructure.Tests.Nurseries;

public sealed class GooglePlacesClientTests
{
    [Fact]
    public async Task queLaBusquedaPidaViverosCercaYReutiliceLaCacheSinOtraConsulta()
    {
        var handler = new StubHandler(_ => Json("""
            {
              "places": [
                {
                  "id": "ChIJ123",
                  "displayName": { "text": "Vivero Palermo" },
                  "formattedAddress": "Av. Santa Fe 1000, CABA",
                  "location": { "latitude": -34.5887, "longitude": -58.4158 },
                  "rating": 4.6,
                  "userRatingCount": 87,
                  "googleMapsUri": "https://maps.google.com/?cid=1",
                  "primaryTypeDisplayName": { "text": "Vivero" },
                  "regularOpeningHours": {
                    "openNow": true,
                    "weekdayDescriptions": [
                      "domingo: Cerrado",
                      "lunes: 09:00–18:00",
                      "martes: 09:00–18:00",
                      "miércoles: 09:00–18:00",
                      "jueves: 09:00–18:00",
                      "viernes: 09:00–18:00",
                      "sábado: 09:00–13:00"
                    ]
                  }
                }
              ]
            }
            """));
        var usage = new Mock<IApiUsageTracker>();
        var client = Client(handler, usage.Object, "test-key");

        var first = await client.SearchAsync(-34.588m, -58.416m, 10000);
        var second = await client.SearchAsync(-34.5884m, -58.4164m, 10000);

        var place = Assert.Single(first);
        Assert.Equal("ChIJ123", place.PlaceId);
        Assert.Equal("Vivero Palermo", place.Name);
        Assert.Equal(4.6m, place.Rating);
        Assert.Equal(87, place.ReviewCount);
        Assert.Equal("Vivero", place.Category);
        Assert.StartsWith("Abierto", place.HoursLabel);
        Assert.Same(first, second);
        Assert.Equal(1, handler.Calls);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal("https://places.googleapis.com/v1/places:searchText", handler.LastRequest.RequestUri!.ToString());
        Assert.Equal("test-key", handler.LastRequest.Headers.GetValues("X-Goog-Api-Key").Single());
        Assert.DoesNotContain("reviews", handler.LastRequest.Headers.GetValues("X-Goog-FieldMask").Single());
        var body = handler.LastBody!;
        Assert.Contains("\"textQuery\":\"vivero\"", body);
        Assert.Contains("\"locationBias\"", body);
        usage.Verify(tracker => tracker.RegisterUsageAsync("GooglePlaces", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queLasOpinionesConservenAutorEnlaceYEstrellas()
    {
        var handler = new StubHandler(_ => Json("""
            {
              "id": "ChIJ123",
              "rating": 4.4,
              "userRatingCount": 10,
              "googleMapsUri": "https://maps.google.com/?cid=1",
              "reviews": [
                {
                  "name": "places/ChIJ123/reviews/abc",
                  "rating": 5,
                  "text": { "text": "Buen asesoramiento." },
                  "publishTime": "2026-10-02T18:30:00Z",
                  "authorAttribution": {
                    "displayName": "Marina",
                    "uri": "https://maps.google.com/contrib/marina"
                  }
                },
                { "name": "places/ChIJ123/reviews/sin-texto", "rating": 4 }
              ]
            }
            """));
        var client = Client(handler, Mock.Of<IApiUsageTracker>(), "test-key");

        var result = await client.GetReviewsAsync("ChIJ123");

        var review = Assert.Single(result.Reviews);
        Assert.Equal(4.4m, result.Rating);
        Assert.Equal(10, result.ReviewCount);
        Assert.Equal("Marina", review.AuthorName);
        Assert.Equal("https://maps.google.com/contrib/marina", review.AuthorUri);
        Assert.Equal("Buen asesoramiento.", review.Comment);
        Assert.Equal(5, review.Rating);
        Assert.Equal("places/ChIJ123/reviews/abc", review.SourceId);
    }

    [Fact]
    public async Task queSinClaveNoConsulteGoogle()
    {
        var handler = new StubHandler(_ => Json("{}"));
        var usage = new Mock<IApiUsageTracker>();
        var client = Client(handler, usage.Object, "");

        var exception = await Assert.ThrowsAsync<NurseryPlacesUnavailableException>(() =>
            client.SearchAsync(-34.58m, -58.42m, 10000));

        Assert.Contains("GooglePlaces:ApiKey", exception.Message);
        Assert.Equal(0, handler.Calls);
        usage.Verify(tracker => tracker.RegisterUsageAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlLlegarAlLimiteNoConsulteGoogle()
    {
        var handler = new StubHandler(_ => Json("{}"));
        var usage = new Mock<IApiUsageTracker>();
        usage.Setup(tracker => tracker.EnsureWithinLimitAsync("GooglePlaces", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ApiUsageLimitReachedException("GooglePlaces", 50));
        var client = Client(handler, usage.Object, "test-key");

        await Assert.ThrowsAsync<ApiUsageLimitReachedException>(() => client.SearchAsync(-34.58m, -58.42m, 10000));

        Assert.Equal(0, handler.Calls);
        usage.Verify(tracker => tracker.RegisterUsageAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static GooglePlacesClient Client(StubHandler handler, IApiUsageTracker usage, string apiKey)
    {
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://places.googleapis.com/") };
        return new GooglePlacesClient(
            http,
            Options.Create(new GooglePlacesOptions { ApiKey = apiKey, CacheMinutes = 60 }),
            usage,
            new GooglePlacesResponseCache());
    }

    private static HttpResponseMessage Json(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastRequest = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond(request);
        }
    }
}
