using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BotanIA.Application.Locations;
using Microsoft.Extensions.Caching.Memory;

namespace BotanIA.Infrastructure.Geography;

public sealed class GeorefClient(HttpClient http, IMemoryCache cache) : IGeographyProvider
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    public async Task<IReadOnlyList<ProvinceDto>> GetProvincesAsync(
        CancellationToken cancellationToken = default)
    {
        return await cache.GetOrCreateAsync("georef:provinces", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            var response = await http.GetFromJsonAsync<ProvincesResponse>(
                "provincias?max=24&orden=nombre",
                cancellationToken);
            return (IReadOnlyList<ProvinceDto>)(response?.Provincias
                .Select(x => new ProvinceDto(x.Id, x.Nombre))
                .ToArray() ?? []);
        }) ?? [];
    }

    public async Task<IReadOnlyList<LocalityDto>> GetLocalitiesAsync(
        string provinceId,
        CancellationToken cancellationToken = default)
    {
        var normalizedId = provinceId.Trim();
        return await cache.GetOrCreateAsync($"georef:localities:{normalizedId}", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            var url = $"localidades?provincia={Uri.EscapeDataString(normalizedId)}&max=5000&orden=nombre";
            var response = await http.GetFromJsonAsync<LocalitiesResponse>(url, cancellationToken);
            return (IReadOnlyList<LocalityDto>)(response?.Localidades
                .Where(x => x.Centroide is not null && x.Provincia is not null)
                .Select(ToDto)
                .ToArray() ?? []);
        }) ?? [];
    }

    public async Task<LocalityDto?> GetLocalityAsync(
        string provinceId,
        string localityId,
        CancellationToken cancellationToken = default)
    {
        var localities = await GetLocalitiesAsync(provinceId, cancellationToken);
        return localities.FirstOrDefault(x => x.Id == localityId.Trim() && x.ProvinceId == provinceId.Trim());
    }

    private static LocalityDto ToDto(GeorefLocality locality) => new(
        locality.Id,
        locality.Nombre,
        locality.Provincia!.Id,
        locality.Provincia.Nombre,
        locality.Centroide!.Lat,
        locality.Centroide.Lon);

    private sealed record ProvincesResponse(
        [property: JsonPropertyName("provincias")] GeorefProvince[] Provincias);

    private sealed record LocalitiesResponse(
        [property: JsonPropertyName("localidades")] GeorefLocality[] Localidades);

    private sealed record GeorefProvince(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("nombre")] string Nombre);

    private sealed record GeorefLocality(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("nombre")] string Nombre,
        [property: JsonPropertyName("provincia")] GeorefProvince? Provincia,
        [property: JsonPropertyName("centroide")] GeorefCentroid? Centroide);

    private sealed record GeorefCentroid(
        [property: JsonPropertyName("lat")] decimal Lat,
        [property: JsonPropertyName("lon")] decimal Lon);
}
