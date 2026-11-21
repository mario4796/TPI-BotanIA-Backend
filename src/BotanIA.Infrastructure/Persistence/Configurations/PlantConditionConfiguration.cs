using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PlantConditionConfiguration : IEntityTypeConfiguration<PlantCondition>
{
    public void Configure(EntityTypeBuilder<PlantCondition> builder)
    {
        builder.ToTable("plant_condition", "guidance");
        builder.HasKey(x => x.Code);

        builder.Property(x => x.Code).HasMaxLength(64);
        builder.Property(x => x.DisplayName).HasMaxLength(120);
        builder.Property(x => x.Kind).HasMaxLength(24);
        builder.Property(x => x.IsOutbreakEligible).HasDefaultValue(false);
        builder.Property(x => x.VisualHint).HasMaxLength(240);
        builder.Property(x => x.AffectedCategories).HasMaxLength(160);
        builder.Property(x => x.EnvironmentScope).HasMaxLength(64);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint(
            "ck_plant_condition_code_not_blank",
            "btrim(code) <> ''");
        builder.HasCheckConstraint(
            "ck_plant_condition_display_name_not_blank",
            "btrim(display_name) <> ''");
        builder.HasCheckConstraint(
            "ck_plant_condition_kind",
            "kind IN ('fungal', 'pest', 'abiotic')");
    }
}
