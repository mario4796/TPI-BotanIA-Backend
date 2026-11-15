using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BotanIA.Application.Store;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Store;

public sealed class ShippingService(
    IHttpClientFactory httpClientFactory,
    IOptions<ShippingOptions> options,
    IMemoryCache cache) : IShippingService
{
    private readonly ShippingOptions options = options.Value;

    public async Task<ShippingQuote> CalculateAsync(
        ShippingAddress address,
        CancellationToken cancellationToken = default)
    {
        var destination = $"{address.Address.Trim()}, {address.PostalCode.Trim()}, Argentina";
        var origin = await GeocodeAsync(options.OriginAddress, cancellationToken);
        var target = await GeocodeAsync(destination, cancellationToken);

        if (origin is null || target is null)
            throw new InvalidOperationException("No pudimos ubicar la dirección de entrega. Revisá la dirección y el código postal.");

        var route = await GetRouteAsync(origin, target, cancellationToken);
        var distanceKm = Math.Round(route.DistanceMeters / 1000m, 2);

        if (distanceKm > options.MaxDeliveryDistanceKm)
        {
            return new ShippingQuote(
                false,
                null,
                distanceKm,
                "Para distancias mayores a 30 km, Correo Argentino próximamente.");
        }

        var tier = options.Tiers
            .OrderBy(x => x.MaxKilometers)
            .FirstOrDefault(x => distanceKm <= x.MaxKilometers);

        if (tier is null)
            return new ShippingQuote(false, null, distanceKm, "No hay una tarifa disponible para esta distancia.");

        return new ShippingQuote(true, tier.Price, distanceKm, $"Envío calculado para {distanceKm:0.##} km.");
    }

    private async Task<Coordinates?> GeocodeAsync(string query, CancellationToken cancellationToken)
    {
        var cacheKey = $"shipping:geocode:{query.ToLowerInvariant()}";
        return await cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(12);
            var client = httpClientFactory.CreateClient("ShippingGeocoder");
            var response = await client.GetFromJsonAsync<List<NominatimResult>>(
                $"search?format=jsonv2&limit=1&countrycodes=ar&q={Uri.EscapeDataString(query)}",
                cancellationToken);
            var item = response?.FirstOrDefault();
            return item is null
                || !decimal.TryParse(item.Lat, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lat)
                || !decimal.TryParse(item.Lon, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var lon)
                ? null
                : new Coordinates(lat, lon);
        });
    }

    private async Task<RouteResult> GetRouteAsync(
        Coordinates origin,
        Coordinates target,
        CancellationToken cancellationToken)
    {
        var client = httpClientFactory.CreateClient("ShippingRouter");
        var url = $"route/v1/driving/{origin.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{origin.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)};{target.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{target.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}?overview=false";
        var response = await client.GetFromJsonAsync<OsrmResponse>(url, cancellationToken);
        var route = response?.Routes?.FirstOrDefault();
        return route ?? throw new InvalidOperationException("No pudimos calcular la distancia del envío. Intentá nuevamente.");
    }

    private sealed record Coordinates(decimal Latitude, decimal Longitude);
    private sealed record NominatimResult(
        [property: JsonPropertyName("lat")] string Lat,
        [property: JsonPropertyName("lon")] string Lon);
    private sealed record OsrmResponse([property: JsonPropertyName("routes")] RouteResult[]? Routes);
    private sealed record RouteResult([property: JsonPropertyName("distance")] decimal DistanceMeters);
}
