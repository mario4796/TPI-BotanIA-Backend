using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class DeviceSensorConfiguration : IEntityTypeConfiguration<DeviceSensor>
{
    public void Configure(EntityTypeBuilder<DeviceSensor> builder)
    {
        builder.ToTable("device_sensor", "iot");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Enabled).HasDefaultValue(true);

        builder.HasCheckConstraint("ck_device_sensor_key_not_blank", "btrim(sensor_key) <> ''");
        builder.HasCheckConstraint("ck_device_sensor_measurement_not_blank", "btrim(measurement_type) <> ''");
        builder.HasCheckConstraint("ck_device_sensor_unit_not_blank", "btrim(unit) <> ''");

        builder.HasIndex(x => new { x.DeviceId, x.SensorKey })
            .IsUnique()
            .HasDatabaseName("ux_device_sensor_key");

        builder.HasOne<Device>()
            .WithMany()
            .HasForeignKey(x => x.DeviceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}