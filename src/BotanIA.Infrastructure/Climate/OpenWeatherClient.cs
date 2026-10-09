using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using BotanIA.Application.Climate;

namespace BotanIA.Infrastructure.Climate;

public sealed class OpenWeatherClient : IWeatherProvider
{
    private const string ProviderName = "OpenWeather";
    private static readonly ConcurrentDictionary<string, CacheEntry> Cache = new();

    private readonly HttpClient _httpClient;
    private readonly OpenWeatherOptions _options;

    public OpenWeatherClient(HttpClient httpClient, OpenWeatherOptions options)
    {
        _httpClient = httpClient;
        _options = options;
    }

    public async Task<WeatherProviderSnapshot> GetAsync(
        decimal latitude,
        decimal longitude,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new WeatherProviderException(
                "OpenWeather no está configurado. Falta OpenWeather:ApiKey.");
        }

        var cacheKey = FormattableString.Invariant($"{latitude:F6}:{longitude:F6}");
        if (Cache.TryGetValue(cacheKey, out var cached) && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cached.Snapshot;
        }

        try
        {
            var currentTask = GetCurrentAsync(latitude, longitude, cancellationToken);
            var forecastTask = GetForecastAsync(latitude, longitude, cancellationToken);

            await Task.WhenAll(currentTask, forecastTask);

            var snapshot = new WeatherProviderSnapshot(
                await currentTask,
                await forecastTask,
                DateTimeOffset.UtcNow,
                ProviderName);

            var cacheDuration = TimeSpan.FromMinutes(Math.Clamp(_options.CacheMinutes, 1, 60));
            Cache[cacheKey] = new CacheEntry(snapshot, DateTimeOffset.UtcNow.Add(cacheDuration));
            return snapshot;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (WeatherProviderException)
        {
            throw;
        }
        catch (OperationCanceledException exception)
        {
            throw new WeatherProviderException(
                $"OpenWeather superó el tiempo máximo de espera de {_options.TimeoutSeconds} segundos.",
                exception);
        }
        catch (HttpRequestException exception)
        {
            throw new WeatherProviderException(
                "No se pudo obtener el clima desde OpenWeather.",
                exception);
        }
    }

    private async Task<CurrentWeatherDto> GetCurrentAsync(
        decimal latitude,
        decimal longitude,
        CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetAsync(
            BuildUri("data/2.5/weather", latitude, longitude),
            cancellationToken);
        await EnsureSuccessfulAsync(response, cancellationToken);

        var payload = await response.Content.ReadFromJsonAsync<CurrentResponse>(cancellationToken);
        var condition = payload?.Weather.FirstOrDefault();
        if (payload is null || condition is null)
        {
            throw new WeatherProviderException("OpenWeather devolvió una respuesta actual inválida.");
        }

        return new CurrentWeatherDto(
            DateTimeOffset.FromUnixTimeSeconds(payload.Timestamp),
            payload.Main.Temperature,
            payload.Main.FeelsLike,
            payload.Main.Humidity,
            payload.Main.Pressure,
            MetersPerSecondToKilometersPerHour(payload.Wind.Speed),
            payload.Wind.Direction,
            payload.Clouds.All,
            payload.Visibility,
            payload.Rain?.LastHour,
            condition.Id,
            condition.Main,
            condition.Description,
            condition.Icon);
    }

    private async Task<IReadOnlyList<ForecastPeriodDto>> GetForecastAsync(
        decimal latitude,
        decimal longitude,
        CancellationToken cancellationToken)
    {
        var response = await _httpClient.GetAsync(
            BuildUri("data/2.5/forecast", latitude, longitude),
            cancellationToken);
        await EnsureSuccessfulAsync(response, cancellationToken);

        var payload = await response.Content.ReadFromJsonAsync<ForecastResponse>(cancellationToken);
        if (payload is null || payload.Items.Count == 0)
        {
            throw new WeatherProviderException("OpenWeather devolvió un pronóstico vacío o inválido.");
        }

        return payload.Items.Select(item =>
        {
            var condition = item.Weather.FirstOrDefault()
                ?? throw new WeatherProviderException("Un período del pronóstico no contiene condición climática.");

            return new ForecastPeriodDto(
                DateTimeOffset.FromUnixTimeSeconds(item.Timestamp),
                item.Main.Temperature,
                item.Main.FeelsLike,
                item.Main.Humidity,
                item.Main.Pressure,
                MetersPerSecondToKilometersPerHour(item.Wind.Speed),
                item.Wind.Direction,
                (int)Math.Round(item.RainProbability * 100, MidpointRounding.AwayFromZero),
                item.Rain?.ThreeHours,
                condition.Id,
                condition.Main,
                condition.Description,
                condition.Icon);
        }).ToArray();
    }

    private string BuildUri(string path, decimal latitude, decimal longitude)
    {
        var lat = latitude.ToString(CultureInfo.InvariantCulture);
        var lon = longitude.ToString(CultureInfo.InvariantCulture);
        var key = Uri.EscapeDataString(_options.ApiKey);
        return $"{path}?lat={lat}&lon={lon}&appid={key}&units=metric&lang=es";
    }

    private static async Task EnsureSuccessfulAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "OpenWeather rechazó la API key.",
            HttpStatusCode.TooManyRequests => "OpenWeather alcanzó el límite temporal de consultas.",
            _ => $"OpenWeather respondió con estado {(int)response.StatusCode}."
        };

        _ = await response.Content.ReadAsStringAsync(cancellationToken);
        throw new WeatherProviderException(message);
    }

    private static decimal MetersPerSecondToKilometersPerHour(decimal speed) =>
        Math.Round(speed * 3.6m, 1, MidpointRounding.AwayFromZero);

    private sealed record CacheEntry(WeatherProviderSnapshot Snapshot, DateTimeOffset ExpiresAt);

    private sealed class CurrentResponse
    {
        [JsonPropertyName("dt")]
        public long Timestamp { get; init; }

        [JsonPropertyName("main")]
        public MainData Main { get; init; } = new();

        [JsonPropertyName("weather")]
        public List<WeatherCondition> Weather { get; init; } = [];

        [JsonPropertyName("wind")]
        public WindData Wind { get; init; } = new();

        [JsonPropertyName("clouds")]
        public CloudsData Clouds { get; init; } = new();

        [JsonPropertyName("visibility")]
        public int? Visibility { get; init; }

        [JsonPropertyName("rain")]
        public RainData? Rain { get; init; }
    }

    private sealed class ForecastResponse
    {
        [JsonPropertyName("list")]
        public List<ForecastItem> Items { get; init; } = [];
    }

    private sealed class ForecastItem
    {
        [JsonPropertyName("dt")]
        public long Timestamp { get; init; }

        [JsonPropertyName("main")]
        public MainData Main { get; init; } = new();

        [JsonPropertyName("weather")]
        public List<WeatherCondition> Weather { get; init; } = [];

        [JsonPropertyName("wind")]
        public WindData Wind { get; init; } = new();

        [JsonPropertyName("pop")]
        public decimal RainProbability { get; init; }

        [JsonPropertyName("rain")]
        public RainData? Rain { get; init; }
    }

    private sealed class MainData
    {
        [JsonPropertyName("temp")]
        public decimal Temperature { get; init; }

        [JsonPropertyName("feels_like")]
        public decimal FeelsLike { get; init; }

        [JsonPropertyName("pressure")]
        public int Pressure { get; init; }

        [JsonPropertyName("humidity")]
        public int Humidity { get; init; }
    }

    private sealed class WeatherCondition
    {
        [JsonPropertyName("id")]
        public int Id { get; init; }

        [JsonPropertyName("main")]
        public string Main { get; init; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; init; } = string.Empty;

        [JsonPropertyName("icon")]
        public string Icon { get; init; } = string.Empty;
    }

    private sealed class WindData
    {
        [JsonPropertyName("speed")]
        public decimal Speed { get; init; }

        [JsonPropertyName("deg")]
        public int? Direction { get; init; }
    }

    private sealed class CloudsData
    {
        [JsonPropertyName("all")]
        public int All { get; init; }
    }

    private sealed class RainData
    {
        [JsonPropertyName("1h")]
        public decimal? LastHour { get; init; }

        [JsonPropertyName("3h")]
        public decimal? ThreeHours { get; init; }
    }
}
