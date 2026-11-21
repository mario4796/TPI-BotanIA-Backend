using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class InfectionOutbreakConfiguration : IEntityTypeConfiguration<InfectionOutbreak>
{
    public void Configure(EntityTypeBuilder<InfectionOutbreak> builder)
    {
        builder.ToTable("infection_outbreak", "guidance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.LocalityGeorefId).HasMaxLength(64);
        builder.Property(x => x.ProvinceGeorefId).HasMaxLength(64);
        builder.Property(x => x.LocalityName).HasMaxLength(160);
        builder.Property(x => x.ProvinceName).HasMaxLength(120);
        builder.Property(x => x.ConditionCode).HasMaxLength(64);
        builder.Property(x => x.PrimarySpeciesName).HasMaxLength(160);
        builder.Property(x => x.WeatherContext).HasMaxLength(240);
        builder.Property(x => x.Status).HasMaxLength(24).HasDefaultValue("active");
        builder.Property(x => x.DetectedAt).HasDefaultValueSql("now()");
        builder.Property(x => x.LastCaseAt).HasDefaultValueSql("now()");
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint(
            "ck_infection_outbreak_locality_not_blank",
            "btrim(locality_georef_id) <> '' AND btrim(locality_name) <> ''");
        builder.HasCheckConstraint(
            "ck_infection_outbreak_province_not_blank",
            "btrim(province_georef_id) <> '' AND btrim(province_name) <> ''");
        builder.HasCheckConstraint(
            "ck_infection_outbreak_counts",
            "affected_users_count >= 1 AND cases_count >= affected_users_count");
        builder.HasCheckConstraint(
            "ck_infection_outbreak_status",
            "status IN ('active', 'expired')");
        builder.HasCheckConstraint(
            "ck_infection_outbreak_dates",
            "expires_at > window_start");

        builder.HasIndex(x => new { x.LocalityGeorefId, x.ConditionCode })
            .IsUnique()
            .HasFilter("status = 'active'")
            .HasDatabaseName("ux_infection_outbreak_active_locality_condition");

        builder.HasIndex(x => new { x.Status, x.ExpiresAt })
            .HasDatabaseName("ix_infection_outbreak_status_expires");

        builder.HasIndex(x => new { x.LocalityGeorefId, x.Status, x.LastCaseAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_infection_outbreak_locality_status_time");

        builder.HasOne<PlantCondition>()
            .WithMany()
            .HasForeignKey(x => x.ConditionCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
