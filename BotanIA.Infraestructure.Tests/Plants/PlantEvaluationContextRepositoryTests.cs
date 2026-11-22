using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Repositories.Plants;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BotanIA.Infraestructure.Tests.Plants;

public sealed class PlantEvaluationContextRepositoryTests : IDisposable
{
    private readonly BotanIADbContext _context;
    private readonly PlantEvaluationContextRepository _repository;

    public PlantEvaluationContextRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new BotanIADbContext(options);
        _repository = new PlantEvaluationContextRepository(_context);
    }

    [Fact]
    public async Task GetPlantContextSourceDataAsync_ReturnsBoundedScopedDataAndLatestValidSensor()
    {
        var now = new DateTimeOffset(2026, 11, 19, 18, 0, 0, TimeSpan.Zero);
        var ownerId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var otherPlantId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var sensorId = Guid.NewGuid();
        var runId = Guid.NewGuid();

        _context.LocationAreas.Add(new LocationArea
        {
            Id = areaId,
            LocationId = locationId,
            Name = "Balcón norte"
        });
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = ownerId,
            LocationId = locationId,
            LocationAreaId = areaId,
            Name = "Jazmín"
        };
        _context.Plants.Add(plant);

        _context.CareEvents.AddRange(
            new CareEvent
            {
                PlantId = plantId,
                CareType = "watering",
                OccurredAt = now.AddDays(-35)
            },
            new CareEvent
            {
                PlantId = plantId,
                CareType = "watering",
                Amount = 300,
                Unit = "ml",
                OccurredAt = now.AddDays(-1)
            });

        _context.AiRuns.Add(new AiRun
        {
            Id = runId,
            PlantId = plantId,
            LocationId = locationId,
            Purpose = "follow_up",
            Provider = "LM Studio",
            Model = "gemma",
            Status = "completed"
        });
        _context.EvaluationFeedbacks.AddRange(
            new EvaluationFeedback
            {
                EvaluationId = runId,
                AuthorUserId = ownerId,
                LocationId = locationId,
                PlantId = plantId,
                Usefulness = "useful",
                UpdatedAt = now.AddDays(-2)
            },
            new EvaluationFeedback
            {
                EvaluationId = Guid.NewGuid(),
                AuthorUserId = ownerId,
                LocationId = locationId,
                PlantId = otherPlantId,
                Usefulness = "not_useful",
                UpdatedAt = now.AddDays(-1)
            });

        _context.DevicePlantAssignments.Add(new DevicePlantAssignment
        {
            DeviceId = deviceId,
            PlantId = plantId,
            AssignedAt = now.AddDays(-5)
        });
        _context.DeviceSensors.Add(new DeviceSensor
        {
            Id = sensorId,
            DeviceId = deviceId,
            SensorKey = "soil_moisture_1",
            MeasurementType = "soil_moisture",
            Unit = "%",
            Enabled = true
        });
        _context.SensorReadings.AddRange(
            new SensorReading
            {
                DeviceSensorId = sensorId,
                Value = 99m,
                Quality = "invalid",
                ObservedAt = now.AddMinutes(-5)
            },
            new SensorReading
            {
                DeviceSensorId = sensorId,
                Value = 47m,
                Quality = "valid",
                ObservedAt = now.AddMinutes(-10)
            });

        await _context.SaveChangesAsync();

        var data = await _repository.GetPlantContextSourceDataAsync(
            plant,
            now.AddDays(-30),
            now.AddHours(-24));

        Assert.Equal("Balcón norte", data.AreaName);
        Assert.Single(data.RecentCareEvents);
        Assert.Single(data.RecentFeedbacks);
        Assert.Equal(plantId, data.RecentFeedbacks[0].PlantId);
        Assert.Equal(47m, data.SoilMoisturePercent);
        Assert.True(data.RatedAiRuns.ContainsKey(runId));
    }

    public void Dispose() => _context.Dispose();
}
