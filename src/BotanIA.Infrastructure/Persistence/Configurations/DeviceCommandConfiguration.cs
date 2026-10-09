using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class DeviceCommandConfiguration : IEntityTypeConfiguration<DeviceCommand>
{
    public void Configure(EntityTypeBuilder<DeviceCommand> builder)
    {
        builder.ToTable("device_command", "iot");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Source).HasDefaultValue("user");
        builder.Property(x => x.Parameters)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'{}'::jsonb");
        builder.Property(x => x.Status).HasDefaultValue("requested");

        builder.HasCheckConstraint("ck_device_command_type_not_blank", "btrim(command_type) <> ''");
        builder.HasCheckConstraint("ck_device_command_source", "source IN ('user', 'rule', 'system')");
        builder.HasCheckConstraint(
            "ck_device_command_status",
            "status IN ('requested', 'accepted', 'published', 'received', 'running', 'confirmed', 'rejected', 'timed_out', 'failed', 'cancelled')");
        builder.HasCheckConstraint("ck_device_command_expiration", "expires_at > requested_at");
        builder.HasCheckConstraint(
            "ck_device_command_duration",
            "requested_duration_seconds IS NULL OR requested_duration_seconds BETWEEN 1 AND 1800");

        builder.HasIndex(x => new { x.DeviceId, x.RequestedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_device_command_device_requested");

        builder.HasIndex(x => new { x.Status, x.ExpiresAt })
            .HasFilter("status IN ('requested', 'accepted', 'published', 'received', 'running')")
            .HasDatabaseName("ix_device_command_pending");

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.RequestedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}