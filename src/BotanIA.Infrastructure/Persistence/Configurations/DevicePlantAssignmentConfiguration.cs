using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class DevicePlantAssignmentConfiguration : IEntityTypeConfiguration<DevicePlantAssignment>
{
    public void Configure(EntityTypeBuilder<DevicePlantAssignment> builder)
    {
        builder.ToTable("device_plant_assignment", "iot");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Channel).HasDefaultValue(0);
        builder.HasCheckConstraint("ck_assignment_channel", "channel BETWEEN 0 AND 3");

        builder.HasCheckConstraint(
            "ck_assignment_dates",
            "unassigned_at IS NULL OR unassigned_at >= assigned_at");

        builder.HasIndex(x => new { x.DeviceId, x.Channel })
            .IsUnique()
            .HasFilter("unassigned_at IS NULL")
            .HasDatabaseName("ux_device_active_assignment");

        builder.HasIndex(x => x.PlantId).IsUnique().HasFilter("unassigned_at IS NULL")
            .HasDatabaseName("ux_plant_active_assignment");

        builder.HasIndex(x => new { x.PlantId, x.AssignedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_assignment_plant_history");

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
