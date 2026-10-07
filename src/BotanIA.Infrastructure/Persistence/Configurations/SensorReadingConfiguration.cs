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

        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Value).HasPrecision(18, 6);
        builder.Property(x => x.RawPayload).HasColumnType("jsonb");
    }
}
