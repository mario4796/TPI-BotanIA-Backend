using System.Text.Json;
using BotanIA.Application.Climate;
using BotanIA.Application.Climate.DTOs;
using BotanIA.Application.Climate.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantEvaluationContextBuilderTests
{
    [Fact]
    public async Task BuildAsync_FiltersRegistrationAndOtherPlantFeedbacks_AndTagsGardenGeneral()
    {
        var now = new DateTimeOffset(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var otherPlantId = Guid.NewGuid();
        var aiRunId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            LocationAreaId = areaId,
            Name = "Tomate cherry",
            LifecycleStage = "mature",
            Environment = "outdoor",
            PotType = "Maceta barro"
        };
        var species = new Species
        {
            CommonName = "Tomate",
            ScientificName = "Solanum lycopersicum"
        };
        var referencePhoto = new PlantPhoto
        {
            PlantId = plantId,
            StorageKey = "ref.jpg",
            Kind = "profile",
            CapturedAt = now.AddDays(-10)
        };

        var sourceData = new PlantEvaluationContextSourceData(
            "Balcón",
            [
                new CareEvent
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    CareType = "watering",
                    Amount = 400,
                    Unit = "ml",
                    Notes = "Riego matutino",
                    OccurredAt = now.AddDays(-2)
                }
            ],
            [
                new HealthAssessment
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    HealthStatus = "healthy",
                    Summary = "Alta inicial",
                    Source = "human",
                    TriggerCode = "registration",
                    AssessedAt = now.AddDays(-10)
                },
                new HealthAssessment
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    HealthStatus = "mild_stress",
                    Summary = "Puntas secas",
                    Source = "ai",
                    TriggerCode = "photo_diagnosis",
                    AssessedAt = now.AddDays(-5)
                }
            ],
            [
                new EvaluationFeedback
                {
                    Id = Guid.NewGuid(),
                    EvaluationId = aiRunId,
                    AuthorUserId = userId,
                    LocationId = locationId,
                    PlantId = plantId,
                    Usefulness = "partial",
                    ActionTaken = "some",
                    Observation = "La moví a media sombra.",
                    UpdatedAt = now.AddDays(-3)
                },
                new EvaluationFeedback
                {
                    Id = Guid.NewGuid(),
                    EvaluationId = Guid.NewGuid(),
                    AuthorUserId = userId,
                    LocationId = locationId,
                    PlantId = null,
                    Usefulness = "useful",
                    ActionTaken = "all",
                    Observation = "Protegí todo el balcón del viento.",
                    UpdatedAt = now.AddDays(-1)
                },
                new EvaluationFeedback
                {
                    Id = Guid.NewGuid(),
                    EvaluationId = Guid.NewGuid(),
                    AuthorUserId = userId,
                    LocationId = locationId,
                    PlantId = otherPlantId,
                    Usefulness = "not_useful",
                    Observation = "Feedback de otra planta vecina"
                }
            ],
            new Dictionary<Guid, AiRun>
            {
                [aiRunId] = new AiRun
                {
                    Id = aiRunId,
                    ValidatedResult = JsonDocument.Parse("""{"recommendations":["Regar menos seguido"]}""")
                }
            },
            [
                new PlantObservation
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    Note = "Apareció un brote nuevo.",
                    CreatedAt = now.AddHours(-12)
                }
            ],
            now.AddHours(-1),
            44m,
            68m,
            23m);

        var repository = new Mock<IPlantEvaluationContextRepository>(MockBehavior.Strict);
        repository
            .Setup(r => r.GetPlantContextSourceDataAsync(
                plant,
                now.AddDays(-30),
                now.AddHours(-24),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(sourceData);

        var weatherService = new Mock<IWeatherService>(MockBehavior.Strict);
        weatherService
            .Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("OpenWeather offline"));

        var builder = new PlantEvaluationContextBuilder(
            repository.Object,
            weatherService.Object,
            new FixedTimeProvider(now));

        var context = await builder.BuildAsync(plant, species, referencePhoto, now);

        Assert.Single(context.RecentCareEvents);
        Assert.Single(context.PreviousAssessments);
        Assert.Equal("mild_stress", context.PreviousAssessments[0].HealthStatus);
        Assert.Equal(3, context.RelevantFeedbacks.Count);
        Assert.DoesNotContain(context.RelevantFeedbacks, item => item.Comment == "Feedback de otra planta vecina");
        Assert.Contains(context.RelevantFeedbacks, item => item.Scope == "garden_general");
        Assert.NotNull(context.Sensor);
        Assert.Equal(44m, context.Sensor!.SoilMoisturePercent);
        Assert.NotNull(context.Weather);
        Assert.False(context.Weather!.Available);
        Assert.Null(context.PotVolumeLiters);
        Assert.False(string.IsNullOrWhiteSpace(context.ContextHash));
        Assert.Equal(1, context.Metadata.CareEventsCount);
        Assert.Equal(1, context.Metadata.PreviousAssessmentsCount);
        Assert.Equal(2, context.Metadata.FeedbacksCount);
        Assert.Equal(1, context.Metadata.ObservationsCount);
        Assert.Equal(1, context.Metadata.GardenGeneralFeedbacksCount);
        Assert.True(context.Metadata.IncludedSensor);
        Assert.False(context.Metadata.IncludedWeather);
        Assert.True(context.CanonicalJson.Length <= 8_000);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
