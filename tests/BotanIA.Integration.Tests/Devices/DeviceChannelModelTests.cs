using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceChannelModelTests
{
    [Fact]
    public void ChannelMigrationSnapshotMatchesTheCurrentModelWithoutOpeningADatabaseConnection()
    {
        using var db = new BotanIADbContext(new DbContextOptionsBuilder<BotanIADbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=model_check;Username=unused")
            .UseSnakeCaseNamingConvention().Options);
        var snapshot = db.GetService<IMigrationsAssembly>().ModelSnapshot!.Model;
        var initialized = db.GetService<IModelRuntimeInitializer>().Initialize(snapshot, designTime: true);
        var changes = db.GetService<IMigrationsModelDiffer>().GetDifferences(initialized.GetRelationalModel(),
            db.GetService<IDesignTimeModel>().Model.GetRelationalModel());
        // Other features already have pending snapshot changes. Guard the table
        // changed by this feature without folding unrelated migrations into it.
        Assert.DoesNotContain(changes, change =>
            (string?)change.GetType().GetProperty("Table")?.GetValue(change) == "device_plant_assignment");
        var assignment = db.Model.FindEntityType(typeof(DevicePlantAssignment))!;
        Assert.Contains(assignment.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(p => p.Name).SequenceEqual(new[] { "DeviceId", "Channel" }));
        Assert.Contains(assignment.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(p => p.Name).SequenceEqual(new[] { "PlantId" }));
    }
}
