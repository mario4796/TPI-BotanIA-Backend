using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PlantConfiguration : IEntityTypeConfiguration<Plant>
{
    public void Configure(EntityTypeBuilder<Plant> builder)
    {
        builder.ToTable("plant", "garden");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.LifecycleStage).HasDefaultValue("mature");
        builder.Property(x => x.WateringSource).HasDefaultValue("catalog");
        builder.Property(x => x.PotVolumeLiters).HasPrecision(8, 2);
        builder.HasCheckConstraint("ck_plant_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint(
            "ck_plant_lifecycle_stage",
            "lifecycle_stage IN ('seed', 'seedling', 'juvenile', 'mature')");
        builder.HasCheckConstraint(
            "ck_plant_environment",
            "environment IS NULL OR environment IN ('indoor', 'outdoor', 'covered')");
        builder.HasCheckConstraint(
            "ck_plant_pot_volume",
            "pot_volume_liters IS NULL OR pot_volume_liters > 0");
        builder.HasCheckConstraint(
            "ck_plant_watering_interval",
            "calculated_watering_interval_hours IS NULL OR calculated_watering_interval_hours > 0");
        builder.HasCheckConstraint(
            "ck_plant_watering_source",
            "watering_source IN ('catalog', 'fallback', 'sensor', 'user')");
        builder.HasIndex(x => x.OwnerUserId).HasDatabaseName("ix_plant_owner");
        builder.HasIndex(x => x.LocationId).HasDatabaseName("ix_plant_location");
        builder.HasIndex(x => x.LocationAreaId).HasDatabaseName("ix_plant_location_area");
        builder.HasIndex(x => x.SpeciesId).HasDatabaseName("ix_plant_species");
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Species>()
            .WithMany()
            .HasForeignKey(x => x.SpeciesId)
            .IsRequired(false)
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
