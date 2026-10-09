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
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
