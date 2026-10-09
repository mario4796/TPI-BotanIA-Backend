using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class CareEventConfiguration : IEntityTypeConfiguration<CareEvent>
{
    public void Configure(EntityTypeBuilder<CareEvent> builder)
    {
        builder.ToTable("care_event", "garden");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(12, 3);
        builder.Property(x => x.Source).HasDefaultValue("manual");

        builder.HasCheckConstraint("ck_care_event_type_not_blank", "btrim(care_type) <> ''");
        builder.HasCheckConstraint("ck_care_event_source", "source IN ('manual', 'device', 'system')");
        builder.HasCheckConstraint("ck_care_event_amount", "amount IS NULL OR amount >= 0");
        builder.HasCheckConstraint(
            "ck_care_event_amount_unit",
            "(amount IS NULL AND unit IS NULL) OR (amount IS NOT NULL AND unit IS NOT NULL)");

        builder.HasIndex(x => new { x.PlantId, x.OccurredAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_care_event_plant_occurred");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.PerformedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<DeviceCommand>()
            .WithMany()
            .HasForeignKey(x => x.RelatedCommandId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}