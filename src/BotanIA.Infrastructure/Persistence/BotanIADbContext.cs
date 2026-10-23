using BotanIA.Application.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Persistence;

public sealed class BotanIADbContext : DbContext, IUnitOfWork
{
    public BotanIADbContext(DbContextOptions<BotanIADbContext> options) : base(options)
    {
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<Species> Species => Set<Species>();
    public DbSet<Plant> Plants => Set<Plant>();
    public DbSet<PlantPhoto> PlantPhotos => Set<PlantPhoto>();
    public DbSet<CareEvent> CareEvents => Set<CareEvent>();
    public DbSet<PlantTask> PlantTasks => Set<PlantTask>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DeviceSensor> DeviceSensors => Set<DeviceSensor>();
    public DbSet<DevicePlantAssignment> DevicePlantAssignments => Set<DevicePlantAssignment>();
    public DbSet<DeviceCommand> DeviceCommands => Set<DeviceCommand>();
    public DbSet<DeviceCommandEvent> DeviceCommandEvents => Set<DeviceCommandEvent>();
    public DbSet<SensorReading> SensorReadings => Set<SensorReading>();
    public DbSet<AiRun> AiRuns => Set<AiRun>();
    public DbSet<HealthAssessment> HealthAssessments => Set<HealthAssessment>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();
    public DbSet<PlantCompatibility> PlantCompatibilities { get; set; }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BotanIADbContext).Assembly);
    }
}