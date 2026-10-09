using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class DeviceCommandEventConfiguration : IEntityTypeConfiguration<DeviceCommandEvent>
{
    public void Configure(EntityTypeBuilder<DeviceCommandEvent> builder)
    {
        builder.ToTable("device_command_event", "iot");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id).UseIdentityAlwaysColumn();
        builder.Property(x => x.Details).HasColumnType("jsonb");

        builder.HasCheckConstraint(
            "ck_device_command_event_type",
            "event_type IN ('requested', 'accepted', 'published', 'received', 'started', 'confirmed', 'rejected', 'timed_out', 'failed', 'cancelled')");

        builder.HasIndex(x => new { x.CommandId, x.OccurredAt })
            .HasDatabaseName("ix_command_event_command_time");

        builder.HasOne<DeviceCommand>()
            .WithMany()
            .HasForeignKey(x => x.CommandId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}