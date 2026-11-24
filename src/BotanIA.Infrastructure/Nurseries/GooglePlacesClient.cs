using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BotanIA.Application.ApiUsage;
using BotanIA.Application.Nurseries;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Nurseries;

public sealed class GooglePlacesClient : INurseryPlacesProvider
{
    public const string ApiName = "GooglePlaces";
    private const string SearchFieldMask =
        "places.id,places.displayName,places.formattedAddress,places.location,places.rating,places.userRatingCount,places.regularOpeningHours,places.googleMapsUri,places.primaryTypeDisplayName";
    private const string ReviewsFieldMask = "id,rating,userRatingCount,googleMapsUri,reviews";

    private readonly HttpClient _httpClient;
    private readonly GooglePlacesOptions _options;
    private readonly IApiUsageTracker _usage;
    private readonly GooglePlacesResponseCache _cache;

    public GooglePlacesClient(
        HttpClient httpClient,
        IOptions<GooglePlacesOptions> options,
        IApiUsageTracker usage,
        GooglePlacesResponseCache cache)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _usage = usage;
        _cache = cache;
    }

    public async Task<IReadOnlyList<NurseryPlace>> SearchAsync(
        decimal latitude,
        decimal longitude,
        int radiusMeters,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = FormattableString.Invariant($"search:{latitude:F3}:{longitude:F3}:{radiusMeters}");
        if (_cache.TryGet(cacheKey, out IReadOnlyList<NurseryPlace>? cached) && cached is not null)
        {
            return cached;
        }

        using var document = await SendAsync(
            HttpMethod.Post,
            "v1/places:searchText",
            SearchFieldMask,
            new
            {
                textQuery = string.IsNullOrWhiteSpace(_options.TextQuery) ? "vivero" : _options.TextQuery.Trim(),
                languageCode = _options.LanguageCode,
                regionCode = _options.RegionCode,
                pageSize = 20,
                locationBias = new
                {
                    circle = new
                    {
                        center = new
                        {
                            latitude = decimal.ToDouble(latitude),
                            longitude = decimal.ToDouble(longitude)
                        },
                        radius = radiusMeters
                    }
                }
            },
            cancellationToken);

        var places = document.RootElement.TryGetProperty("places", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().Select(ParsePlace).OfType<NurseryPlace>().ToArray()
            : [];

        _cache.Set(cacheKey, (IReadOnlyList<NurseryPlace>)places, CacheLifetime());
        return places;
    }

    public async Task<NurseryPlaceReviews> GetReviewsAsync(
        string placeId,
        CancellationToken cancellationToken = default)
    {
        var cacheKey = "reviews:" + placeId;
        if (_cache.TryGet(cacheKey, out NurseryPlaceReviews? cached) && cached is not null)
        {
            return cached;
        }

        var path = "v1/places/"
            + Uri.EscapeDataString(placeId)
            + "?languageCode="
            + Uri.EscapeDataString(_options.LanguageCode);

        using var document = await SendAsync(HttpMethod.Get, path, ReviewsFieldMask, body: null, cancellationToken);
        var reviews = ParseReviews(document.RootElement);
        _cache.Set(cacheKey, reviews, CacheLifetime());
        return reviews;
    }

    private async Task<JsonDocument> SendAsync(
        HttpMethod method,
        string path,
        string fieldMask,
        object? body,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new NurseryPlacesUnavailableException(
                "Google Places no está configurado. Falta GooglePlaces:ApiKey.");
        }

        await _usage.EnsureWithinLimitAsync(ApiName, cancellationToken);
        await _usage.RegisterUsageAsync(ApiName, cancellationToken);

        using var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation("X-Goog-Api-Key", _options.ApiKey.Trim());
        request.Headers.TryAddWithoutValidation("X-Goog-FieldMask", fieldMask);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new NurseryPlacesUnavailableException(
                $"Google Places superó el tiempo máximo de espera de {_options.TimeoutSeconds} segundos.");
        }
        catch (HttpRequestException exception)
        {
            throw new NurseryPlacesUnavailableException(
                "No se pudo consultar Google Places.",
                exception);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                throw new NurseryPlacesUnavailableException(Describe(response.StatusCode));
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        }
    }

    private TimeSpan CacheLifetime() => TimeSpan.FromMinutes(Math.Clamp(_options.CacheMinutes, 1, 60 * 24 * 30));

    private static NurseryPlace? ParsePlace(JsonElement place)
    {
        var placeId = Text(place, "id");
        var name = LocalizedText(place, "displayName");
        if (string.IsNullOrWhiteSpace(placeId) || string.IsNullOrWhiteSpace(name)
            || !place.TryGetProperty("location", out var location)
            || !location.TryGetProperty("latitude", out var latitudeNode)
            || !location.TryGetProperty("longitude", out var longitudeNode))
        {
            return null;
        }

        var category = LocalizedText(place, "primaryTypeDisplayName");
        return new NurseryPlace(
            placeId,
            name,
            BlankAs(Text(place, "formattedAddress"), "Dirección no informada"),
            RoundCoordinate(latitudeNode.GetDouble()),
            RoundCoordinate(longitudeNode.GetDouble()),
            HoursLabel(place),
            string.IsNullOrWhiteSpace(category) ? "Vivero" : category,
            DecimalOrNull(place, "rating"),
            IntOrZero(place, "userRatingCount"),
            Text(place, "googleMapsUri"));
    }

    private static NurseryPlaceReviews ParseReviews(JsonElement place)
    {
        var reviews = place.TryGetProperty("reviews", out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().Select(ParseReview).OfType<NurseryPlaceReview>().ToArray()
            : [];

        return new NurseryPlaceReviews(
            DecimalOrNull(place, "rating"),
            IntOrZero(place, "userRatingCount"),
            Text(place, "googleMapsUri"),
            reviews);
    }

    private static NurseryPlaceReview? ParseReview(JsonElement review)
    {
        var comment = LocalizedText(review, "text");
        var rating = review.TryGetProperty("rating", out var ratingNode) && ratingNode.TryGetInt32(out var stars)
            ? stars
            : 0;
        if (string.IsNullOrWhiteSpace(comment) || rating is < 1 or > 5)
        {
            return null;
        }

        var author = review.TryGetProperty("authorAttribution", out var attribution) ? attribution : default;
        var authorName = author.ValueKind == JsonValueKind.Object ? Text(author, "displayName") : null;
        var sourceId = Text(review, "name") ?? comment;
        var publishedAt = review.TryGetProperty("publishTime", out var published)
            && published.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(published.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
            ? parsed
            : DateTimeOffset.UtcNow;

        return new NurseryPlaceReview(
            sourceId,
            string.IsNullOrWhiteSpace(authorName) ? "Usuario de Google" : authorName,
            author.ValueKind == JsonValueKind.Object ? Text(author, "uri") : null,
            rating,
            comment,
            publishedAt);
    }

    private static string HoursLabel(JsonElement place)
    {
        if (!place.TryGetProperty("regularOpeningHours", out var hours) || hours.ValueKind != JsonValueKind.Object)
        {
            return "Horario no informado";
        }

        var openNow = hours.TryGetProperty("openNow", out var openNode) && openNode.ValueKind == JsonValueKind.True;
        var prefix = openNow ? "Abierto" : "Cerrado";
        if (!hours.TryGetProperty("weekdayDescriptions", out var days) || days.ValueKind != JsonValueKind.Array)
        {
            return prefix;
        }

        var index = (int)LocalNow().DayOfWeek;
        if (index >= days.GetArrayLength())
        {
            return prefix;
        }

        var today = days[index].GetString();
        return string.IsNullOrWhiteSpace(today) ? prefix : $"{prefix} · {today}";
    }

    private static DateTime LocalNow()
    {
        foreach (var timeZoneId in new[] { "America/Argentina/Buenos_Aires", "Argentina Standard Time" })
        {
            try
            {
                var zone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return DateTime.UtcNow;
    }

    private static string Describe(HttpStatusCode statusCode) => statusCode switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Google Places rechazó la API key.",
        HttpStatusCode.TooManyRequests => "Google Places alcanzó el límite temporal de consultas.",
        _ => $"Google Places respondió con estado {(int)statusCode}."
    };

    private static string? Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(property, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string? LocalizedText(JsonElement element, string property)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(property, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.Object ? Text(value, "text") : null;
    }

    private static string BlankAs(string? value, string fallback) =>
        string.IsNullOrWhiteSpace(value) ? fallback : value;

    private static decimal RoundCoordinate(double value) =>
        Math.Round((decimal)value, 6, MidpointRounding.AwayFromZero);

    private static decimal? DecimalOrNull(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value) || value.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return Math.Round((decimal)value.GetDouble(), 1, MidpointRounding.AwayFromZero);
    }

    private static int IntOrZero(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.TryGetInt32(out var number) ? number : 0;
}
