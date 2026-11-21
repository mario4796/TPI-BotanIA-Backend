using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Guidance.Services;
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Guidance;

public sealed class OutbreakQueryServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 21, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task queRetorneNotFoundCuandoElDomicilioNoPerteneceAlUsuario()
    {
        var userId = Guid.NewGuid();
        var foreignLocationId = Guid.NewGuid();

        var locationRepo = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepo
            .Setup(r => r.GetByIdAndOwnerAsync(foreignLocationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);

        var service = new OutbreakQueryService(
            Mock.Of<IOutbreakRepository>(),
            locationRepo.Object,
            new FixedTimeProvider(FixedNow));

        var result = await service.GetActiveForLocationAsync(foreignLocationId, userId);

        Assert.Equal(ActiveOutbreaksQueryStatus.LocationNotFound, result.Status);
        Assert.Empty(result.Outbreaks);
    }

    [Fact]
    public async Task queFiltreSoloFocosQueAfectanPlantasDelUsuarioConResumenAnonimoYRecaudos()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var tomatoId = Guid.NewGuid();
        var cactusId = Guid.NewGuid();

        var locationRepo = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepo
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Location
            {
                Id = locationId,
                OwnerUserId = userId,
                Name = "Casa",
                ProvinceGeorefId = "02",
                Province = "CABA",
                LocalityGeorefId = "02001",
                City = "Palermo"
            });

        var powderyOutbreak = new InfectionOutbreak
        {
            Id = Guid.NewGuid(),
            LocalityGeorefId = "02001",
            ProvinceGeorefId = "02",
            LocalityName = "Palermo",
            ProvinceName = "CABA",
            ConditionCode = "powdery_mildew",
            AffectedUsersCount = 4,
            CasesCount = 5,
            PrimarySpeciesName = "Tomate",
            WeatherContext = "24 °C, 82 % humedad",
            Status = "active",
            WindowStart = FixedNow.AddDays(-14),
            DetectedAt = FixedNow.AddDays(-2),
            LastCaseAt = FixedNow.AddHours(-3),
            ExpiresAt = FixedNow.AddDays(12)
        };

        var blightOutbreak = new InfectionOutbreak
        {
            Id = Guid.NewGuid(),
            LocalityGeorefId = "02001",
            ProvinceGeorefId = "02",
            LocalityName = "Palermo",
            ProvinceName = "CABA",
            ConditionCode = "leaf_miners",
            AffectedUsersCount = 3,
            CasesCount = 3,
            Status = "active",
            WindowStart = FixedNow.AddDays(-14),
            DetectedAt = FixedNow.AddDays(-1),
            LastCaseAt = FixedNow.AddHours(-5),
            ExpiresAt = FixedNow.AddDays(13)
        };

        var outbreakRepo = new Mock<IOutbreakRepository>(MockBehavior.Strict);
        outbreakRepo
            .Setup(r => r.ListActiveByLocalityAsync("02001", FixedNow, It.IsAny<CancellationToken>()))
            .ReturnsAsync([powderyOutbreak, blightOutbreak]);
        outbreakRepo
            .Setup(r => r.ListUserActivePlantCandidatesByLocationAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new OutbreakRecipientPlantCandidate(userId, tomatoId, "Tomate cherry", "Tomate", "Solanum lycopersicum", "vegetable", "indoor"),
                new OutbreakRecipientPlantCandidate(userId, cactusId, "Cactus", "Tuna", "Opuntia", "succulent", "indoor")
            ]);

        var service = new OutbreakQueryService(outbreakRepo.Object, locationRepo.Object, new FixedTimeProvider(FixedNow));

        var result = await service.GetActiveForLocationAsync(locationId, userId);

        Assert.Equal(ActiveOutbreaksQueryStatus.Success, result.Status);
        // leaf_miners es solo outdoor/covered, y las plantas del usuario son indoor -> solo aparece powdery_mildew con Tomate (y no Cactus).
        var active = Assert.Single(result.Outbreaks);
        Assert.Equal(powderyOutbreak.Id, active.Id);
        Assert.Equal("Oídio", active.ConditionName);
        Assert.Equal(4, active.AffectedUsersCount);
        Assert.NotEmpty(active.PreventiveTips);
        var exposed = Assert.Single(active.ExposedPlants);
        Assert.Equal(tomatoId, exposed.PlantId);
        Assert.True(exposed.ExactSpeciesMatch);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
