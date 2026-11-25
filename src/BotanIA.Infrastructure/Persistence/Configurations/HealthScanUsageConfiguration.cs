using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class HealthScanUsageConfiguration : IEntityTypeConfiguration<HealthScanUsage>
{
    public void Configure(EntityTypeBuilder<HealthScanUsage> builder)
    {
        builder.ToTable("health_scan_usage", "guidance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId).IsRequired();
        builder.Property(x => x.PlantId).IsRequired();
        builder.Property(x => x.UsedAt).IsRequired();

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.UserId, x.UsedAt })
            .HasDatabaseName("ix_health_scan_usage_user_used_at");

        builder.HasIndex(x => new { x.UserId, x.PlantId, x.UsedAt })
            .HasDatabaseName("ix_health_scan_usage_user_plant_used_at");
    }
}
