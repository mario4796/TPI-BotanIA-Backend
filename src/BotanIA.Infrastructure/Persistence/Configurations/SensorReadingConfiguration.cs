using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class SensorReadingConfiguration : IEntityTypeConfiguration<SensorReading>
{
    public void Configure(EntityTypeBuilder<SensorReading> builder)
    {
        builder.ToTable("sensor_reading", "iot");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Value).HasPrecision(14, 4);
        builder.Property(x => x.Quality).HasDefaultValue("valid");
        builder.Property(x => x.RawPayload).HasColumnType("jsonb");
        builder.HasCheckConstraint(
            "ck_sensor_reading_quality",
            "quality IN ('valid', 'suspect', 'invalid')");
        builder.HasIndex(x => new { x.DeviceSensorId, x.ObservedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_sensor_reading_sensor_observed");
        builder.HasIndex(x => x.ObservedAt)
            .HasMethod("brin")
            .HasDatabaseName("ix_sensor_reading_observed_brin");
        builder.HasOne<DeviceSensor>()
            .WithMany()
            .HasForeignKey(x => x.DeviceSensorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
