using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class DevicePairingConfiguration : IEntityTypeConfiguration<DevicePairing>
{
    public void Configure(EntityTypeBuilder<DevicePairing> b)
    {
        b.ToTable("device_pairing", "iot", t =>
        {
            t.HasCheckConstraint("ck_pairing_dates", "(expires_at IS NULL OR expires_at > created_at) AND (consumed_at IS NULL OR consumed_at >= created_at) AND (revoked_at IS NULL OR revoked_at >= created_at)");
            t.HasCheckConstraint("ck_pairing_hash", "code_hash ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("ck_pairing_external_id", "external_id ~ '^[A-Za-z0-9_-]{1,64}$'");
        });
        b.HasKey(x => x.Id);
        b.HasIndex(x => x.CodeHash).IsUnique().HasDatabaseName("ux_pairing_hash");
        b.HasIndex(x => x.ExpiresAt).HasDatabaseName("ix_pairing_expiration");
        b.HasIndex(x => x.ExternalId).IsUnique().HasFilter("consumed_at IS NULL AND revoked_at IS NULL")
            .HasDatabaseName("ux_device_activation_pending");
    }
}

public sealed class DeviceTelemetryConfiguration : IEntityTypeConfiguration<DeviceTelemetryMessage>
{
    public void Configure(EntityTypeBuilder<DeviceTelemetryMessage> b)
    {
        b.ToTable("device_telemetry_message", "iot", t =>
        {
            t.HasCheckConstraint("ck_telemetry_sequence", "sequence >= 0");
            t.HasCheckConstraint("ck_telemetry_rssi", "rssi IS NULL OR rssi BETWEEN -127 AND 0");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).UseIdentityAlwaysColumn();
        b.HasIndex(x => new { x.DeviceId, x.BootId, x.Sequence }).IsUnique().HasDatabaseName("ux_telemetry_message_identity");
        b.HasIndex(x => new { x.DeviceId, x.ObservedAt, x.Id }).IsDescending(false, true, true).HasDatabaseName("ix_telemetry_latest");
        b.HasOne<Device>().WithMany().HasForeignKey(x => x.DeviceId).OnDelete(DeleteBehavior.Restrict);
    }
}
