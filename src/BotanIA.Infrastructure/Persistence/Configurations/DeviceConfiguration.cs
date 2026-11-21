using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class DeviceConfiguration : IEntityTypeConfiguration<Device>
{
    public void Configure(EntityTypeBuilder<Device> builder)
    {
        builder.ToTable("device", "iot");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ReportedConfiguration).HasColumnType("jsonb");
        
        builder.Property(x => x.Status).HasDefaultValue("provisioning");
        
        builder.HasCheckConstraint("ck_device_external_id_not_blank", "btrim(external_id) <> ''");
        builder.HasCheckConstraint("ck_device_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint(
            "ck_device_status",
            "status IN ('provisioning', 'online', 'offline', 'fault', 'retired')");
        
        builder.HasIndex(x => x.ExternalId)
            .IsUnique()
            .HasDatabaseName("ux_device_external_id");
        
        builder.HasIndex(x => x.OwnerUserId).HasDatabaseName("ix_device_owner");
        builder.HasIndex(x => x.LocationId).HasDatabaseName("ix_device_location");
        builder.HasIndex(x => x.LocationAreaId).HasDatabaseName("ix_device_location_area");
        builder.HasIndex(x => x.LastSeenAt).HasFilter("retired_at IS NULL AND status = 'online'")
            .HasDatabaseName("ix_device_online_last_seen");
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>()
            .WithMany()
            .HasForeignKey(x => new { x.LocationId, x.OwnerUserId })
            .HasPrincipalKey(x => new { x.Id, x.OwnerUserId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<LocationArea>()
            .WithMany()
            .HasForeignKey(x => new { x.LocationAreaId, x.LocationId })
            .HasPrincipalKey(x => new { x.Id, x.LocationId })
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
