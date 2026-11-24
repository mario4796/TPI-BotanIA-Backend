using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infraestructure.Tests.Plants;

public sealed class PlantTelemetryChannelsTests
{
    [Fact]
    public async Task EachPlantUsesItsOwnSoilChannelAndAnInvalidChannelDoesNotHideOtherPlants()
    {
        await using var db = new BotanIADbContext(new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var device = Guid.NewGuid(); var at = DateTimeOffset.UtcNow;
        var first = Guid.NewGuid(); var second = Guid.NewGuid(); var third = Guid.NewGuid();
        db.DevicePlantAssignments.AddRange(
            new DevicePlantAssignment { DeviceId = device, PlantId = first, Channel = 0, AssignedAt = at.AddMinutes(-1) },
            new DevicePlantAssignment { DeviceId = device, PlantId = second, Channel = 1, AssignedAt = at.AddMinutes(-1) },
            new DevicePlantAssignment { DeviceId = device, PlantId = third, Channel = 2, AssignedAt = at.AddMinutes(-1) });
        await db.SaveChangesAsync();
        await PlantTelemetryTimeline.StageAsync(db, device, at,
            [new("soil_moisture_1", 10, "valid"), new("soil_moisture_2", 99, "invalid"), new("soil_moisture_3", 15, "valid")], default);
        await db.SaveChangesAsync();
        var assessments = await db.HealthAssessments.ToListAsync();
        Assert.Equal(2, assessments.Count);
        Assert.Equal(10m, assessments.Single(a => a.PlantId == first).SoilMoisture);
        Assert.DoesNotContain(assessments, a => a.PlantId == second);
        Assert.Equal(15m, assessments.Single(a => a.PlantId == third).SoilMoisture);
    }
}
