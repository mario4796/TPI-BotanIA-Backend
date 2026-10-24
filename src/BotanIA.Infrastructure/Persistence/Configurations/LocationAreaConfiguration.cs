using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class LocationAreaConfiguration : IEntityTypeConfiguration<LocationArea>
{
    public void Configure(EntityTypeBuilder<LocationArea> builder)
    {
        builder.ToTable("location_area", "garden");
        builder.HasKey(x => x.Id);
        builder.HasAlternateKey(x => new { x.Id, x.LocationId })
            .HasName("ux_location_area_id_location");
        builder.HasCheckConstraint("ck_location_area_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint(
            "ck_location_area_type",
            "area_type IS NULL OR area_type IN ('indoor', 'patio', 'balcony', 'terrace', 'garden', 'greenhouse', 'other')");
        builder.HasCheckConstraint(
            "ck_location_area_exposure",
            "exposure IS NULL OR exposure IN ('indoor', 'outdoor', 'covered')");
        builder.HasIndex(x => x.LocationId).HasDatabaseName("ix_location_area_location");
        builder.HasIndex(x => new { x.LocationId, x.Name })
            .IsUnique()
            .HasFilter("archived_at IS NULL")
            .HasDatabaseName("ux_location_area_active_name");
        builder.HasOne<Location>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
