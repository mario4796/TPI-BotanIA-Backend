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
    public DbSet<HealthAssessment> HealthAssessments => Set<HealthAssessment>();
    public DbSet<Recommendation> Recommendations => Set<Recommendation>();
    public DbSet<InterestItem> InterestItems => Set<InterestItem>();
    public DbSet<PlantCompatibility> PlantCompatibility { get; set; }
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Nursery> Nurseries => Set<Nursery>();
    public DbSet<NurseryReview> NurseryReviews => Set<NurseryReview>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<ApiUsageDaily> ApiUsageDailies { get; set; } = null!;

    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BotanIADbContext).Assembly);

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("products", "store");
            entity.Property(p => p.Price).HasPrecision(10, 2);
            entity.HasMany(p => p.Images)
                  .WithOne()
                  .HasForeignKey(i => i.ProductId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductImage>(entity =>
        {
            entity.ToTable("product_images", "store");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders", "store");
            entity.Property(o => o.TotalAmount).HasPrecision(10, 2);
            entity.Property(o => o.ShippingDistanceKm).HasPrecision(10, 2);
            entity.Property(o => o.ShippingAmount).HasPrecision(10, 2);
            entity.HasMany(o => o.Items)
                  .WithOne()
                  .HasForeignKey(i => i.OrderId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.ToTable("order_items", "store");
            entity.Property(i => i.UnitPrice).HasPrecision(10, 2);
        });

        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.InMemory")
        {
            modelBuilder.Entity<AiRun>().Ignore(x => x.ValidatedResult);
            modelBuilder.Entity<DeviceCommand>().Ignore(x => x.Parameters);
            modelBuilder.Entity<DeviceCommandEvent>().Ignore(x => x.Details);
            modelBuilder.Entity<Recommendation>().Ignore(x => x.Evidence);
            modelBuilder.Entity<SensorReading>().Ignore(x => x.RawPayload);
        }

        base.OnModelCreating(modelBuilder);
    }
}
