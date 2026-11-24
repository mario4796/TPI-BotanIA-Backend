using BotanIA.Application.ApiUsage;
using BotanIA.Application.ApiUsage.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Application.Tests.ApiUsage;

public sealed class ApiUsageTrackerTests
{
    [Fact]
    public async Task queAlLlegarAlLimiteDeGooglePlacesNoPermitaOtraConsulta()
    {
        var repository = new Mock<IApiUsageRepository>();
        repository.Setup(repo => repo.GetByDateAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(
            [
                new ApiUsageDaily { ApiName = "GooglePlaces", RequestCount = 50, Date = DateOnly.FromDateTime(DateTime.UtcNow) }
            ]);
        var tracker = new ApiUsageTracker(repository.Object, Options.Create(new ApiLimitsOptions { GooglePlaces = 50 }));

        var exception = await Assert.ThrowsAsync<ApiUsageLimitReachedException>(() =>
            tracker.EnsureWithinLimitAsync("GooglePlaces"));

        Assert.Equal(50, exception.Limit);
    }

    [Fact]
    public async Task queElResumenIncluyaElConsumoDeGooglePlaces()
    {
        var repository = new Mock<IApiUsageRepository>();
        repository.Setup(repo => repo.GetByDateAsync(It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var tracker = new ApiUsageTracker(
            repository.Object,
            Options.Create(new ApiLimitsOptions { OpenWeather = 1000, PlantNet = 500, GooglePlaces = 50 }));

        var summary = await tracker.GetUsageSummaryAsync();

        var google = Assert.Single(summary, item => item.Api == "GooglePlaces");
        Assert.Equal(0, google.Usadas);
        Assert.Equal(50, google.Limite);
    }
}
