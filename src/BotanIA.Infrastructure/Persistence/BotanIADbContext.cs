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
    public DbSet<PlanSubscription> PlanSubscriptions => Set<PlanSubscription>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();
    public DbSet<Location> Locations => Set<Location>();
    public DbSet<LocationArea> LocationAreas => Set<LocationArea>();
    public DbSet<Species> Species => Set<Species>();
    public DbSet<Plant> Plants => Set<Plant>();
    public DbSet<PlantPhoto> PlantPhotos => Set<PlantPhoto>();
    public DbSet<CareEvent> CareEvents => Set<CareEvent>();
    public DbSet<PlantTask> PlantTasks => Set<PlantTask>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<DevicePairing> DevicePairings => Set<DevicePairing>();
    public DbSet<DeviceTelemetryMessage> DeviceTelemetryMessages => Set<DeviceTelemetryMessage>();
    public DbSet<DeviceSensor> DeviceSensors => Set<DeviceSensor>();
    public DbSet<DevicePlantAssignment> DevicePlantAssignments => Set<DevicePlantAssignment>();
    public DbSet<DeviceCommand> DeviceCommands => Set<DeviceCommand>();
    public DbSet<DeviceCommandEvent> DeviceCommandEvents => Set<DeviceCommandEvent>();
    public DbSet<SensorReading> SensorReadings => Set<SensorReading>();
    public DbSet<AiRun> AiRuns => Set<AiRun>();
    public DbSet<EvaluationFeedback> EvaluationFeedbacks => Set<EvaluationFeedback>();
    public DbSet<PlantCondition> PlantConditions => Set<PlantCondition>();
    public DbSet<InfectionOutbreak> InfectionOutbreaks => Set<InfectionOutbreak>();
    public DbSet<HealthAssessment> HealthAssessments => Set<HealthAssessment>();
    public DbSet<HealthScanUsage> HealthScanUsages => Set<HealthScanUsage>();
    public DbSet<PlantObservation> PlantObservations => Set<PlantObservation>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();
    public DbSet<InterestItem> InterestItems => Set<InterestItem>();
    public DbSet<PlantCompatibility> PlantCompatibility { get; set; }
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationPreferences> NotificationPreferences => Set<NotificationPreferences>();
    public DbSet<NotificationCategoryPreference> NotificationCategoryPreferences => Set<NotificationCategoryPreference>();
    public DbSet<Nursery> Nurseries => Set<Nursery>();
    public DbSet<NurseryReview> NurseryReviews => Set<NurseryReview>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<ApiUsageDaily> ApiUsageDailies { get; set; } = null!;
    public DbSet<TravelMode> TravelModes => Set<TravelMode>();

    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BotanIADbContext).Assembly);

        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
        {
            modelBuilder.Entity<AiRun>().Ignore(x => x.ValidatedResult);
            modelBuilder.Entity<AiRun>().Ignore(x => x.ContextSnapshotJson);
            modelBuilder.Entity<DeviceCommand>().Ignore(x => x.Parameters);
            modelBuilder.Entity<DeviceCommandEvent>().Ignore(x => x.Details);
            modelBuilder.Entity<Recommendation>().Ignore(x => x.Evidence);
            modelBuilder.Entity<SensorReading>().Ignore(x => x.RawPayload);
        }

        base.OnModelCreating(modelBuilder);
    }
}
