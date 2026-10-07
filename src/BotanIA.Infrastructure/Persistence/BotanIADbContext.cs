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
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<SensorReading> SensorReadings => Set<SensorReading>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BotanIADbContext).Assembly);
    }
}