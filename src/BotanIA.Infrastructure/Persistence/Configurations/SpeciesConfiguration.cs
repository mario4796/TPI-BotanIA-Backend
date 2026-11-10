using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class SpeciesConfiguration : IEntityTypeConfiguration<Species>
{
    public void Configure(EntityTypeBuilder<Species> builder)
    {
        builder.ToTable("species", "garden");
        builder.HasKey(x => x.Id);
        
        builder.HasCheckConstraint("ck_species_common_name_not_blank", "btrim(common_name) <> ''");
        builder.HasCheckConstraint(
            "ck_species_base_watering_interval",
            "base_watering_interval_hours IS NULL OR base_watering_interval_hours > 0");
        builder.HasCheckConstraint(
            "ck_species_watering_demand",
            "watering_demand IS NULL OR watering_demand IN ('low', 'medium', 'high', 'unknown')");
        builder.HasIndex(x => x.ScientificName)
            .IsUnique()
            .HasFilter("scientific_name IS NOT NULL")
            .HasDatabaseName("ux_species_scientific_name");
    }
}
