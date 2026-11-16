using BotanIA.Infrastructure;
using BotanIA.Infrastructure.Climate;
using BotanIA.Infrastructure.PlantAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class LmStudioClientConfigurationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void LocalServerCanRunWithoutAuthentication(string? token)
    {
        using var services = CreateServices(options => options.ApiKey = token);
        var factory = services.GetRequiredService<IHttpClientFactory>();
        using var primary = factory.CreateClient(LmStudioOptions.PrimaryClientName);
        using var fallback = factory.CreateClient(LmStudioOptions.LocalClientName);

        Assert.Null(primary.DefaultRequestHeaders.Authorization);
        Assert.Null(fallback.DefaultRequestHeaders.Authorization);
    }

    [Fact]
    public void SameFunnelServerUsesTheTokenForBothModels()
    {
        using var services = CreateServices(options =>
        {
            options.BaseUrl = "https://lm.example.test/v1/";
            options.LocalBaseUrl = "https://lm.example.test/v1/";
            options.ApiKey = "lm-test-token";
        });
        var factory = services.GetRequiredService<IHttpClientFactory>();
        using var primary = factory.CreateClient(LmStudioOptions.PrimaryClientName);
        using var fallback = factory.CreateClient(LmStudioOptions.LocalClientName);

        Assert.Equal("Bearer lm-test-token", primary.DefaultRequestHeaders.Authorization?.ToString());
        Assert.Equal("Bearer lm-test-token", fallback.DefaultRequestHeaders.Authorization?.ToString());
        Assert.Equal("https://lm.example.test/v1/", primary.BaseAddress?.AbsoluteUri);
        Assert.Equal(TimeSpan.FromSeconds(180), primary.Timeout);
    }

    [Theory]
    [InlineData("http://localhost:1234/v1/")]
    [InlineData("https://other.example.test/v1/")]
    [InlineData("http://lm.example.test/v1/")]
    [InlineData("https://lm.example.test:8443/v1/")]
    public void PrimaryTokenIsNotSentToAnotherServer(string fallbackUrl)
    {
        using var services = CreateServices(options =>
        {
            options.BaseUrl = "https://lm.example.test/v1/";
            options.LocalBaseUrl = fallbackUrl;
            options.ApiKey = "primary-only-token";
        });
        using var fallback = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(LmStudioOptions.LocalClientName);

        Assert.Null(fallback.DefaultRequestHeaders.Authorization);
    }

    [Theory]
    [InlineData("fallback-token", "Bearer fallback-token")]
    [InlineData("", null)]
    public void ExplicitFallbackTokenOverridesAutomaticReuse(string localToken, string? expected)
    {
        using var services = CreateServices(options =>
        {
            options.BaseUrl = "https://lm.example.test/v1/";
            options.LocalBaseUrl = options.BaseUrl;
            options.ApiKey = "primary-token";
            options.LocalApiKey = localToken;
        });
        using var fallback = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(LmStudioOptions.LocalClientName);

        Assert.Equal(expected, fallback.DefaultRequestHeaders.Authorization?.ToString());
    }

    private static ServiceProvider CreateServices(Action<LmStudioOptions> configure)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.Configure(configure);
        services.AddInfrastructure(
            "Host=127.0.0.1;Database=unused;Username=unused;Password=unused",
            new OpenWeatherOptions(),
            "unused");
        return services.BuildServiceProvider();
    }
}
