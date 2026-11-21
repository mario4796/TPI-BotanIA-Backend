using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class HealthAssessmentConfiguration : IEntityTypeConfiguration<HealthAssessment>
{
    public void Configure(EntityTypeBuilder<HealthAssessment> builder)
    {
        builder.ToTable("health_assessment", "guidance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Confidence).HasPrecision(5, 4);
        builder.Property(x => x.ConditionLabel).HasMaxLength(80);
        builder.Property(x => x.ConditionCode).HasMaxLength(64);
        builder.Property(x => x.TriggerCode).HasMaxLength(32);
        builder.Property(x => x.SoilMoisture).HasPrecision(5, 2);
        builder.Property(x => x.LightPercent).HasPrecision(5, 2);
        builder.Property(x => x.TemperatureC).HasPrecision(5, 2);

        builder.HasCheckConstraint(
            "ck_health_assessment_status",
            "health_status IN ('healthy', 'recovering', 'stable', 'mild_stress', 'worsening', 'critical', 'unknown')");
        builder.HasCheckConstraint(
            "ck_health_assessment_source",
            "source IN ('human', 'rule', 'ai')");
        builder.HasCheckConstraint(
            "ck_health_assessment_confidence",
            "confidence IS NULL OR confidence BETWEEN 0 AND 1");
        builder.HasCheckConstraint(
            "ck_health_assessment_trigger",
            "trigger_code IS NULL OR trigger_code IN ('registration', 'sensor', 'photo_diagnosis')");

        builder.HasIndex(x => new { x.PlantId, x.AssessedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_health_assessment_plant_time");
        builder.HasIndex(x => x.PhotoId)
            .HasDatabaseName("ix_health_assessment_photo_id");
        builder.HasIndex(x => x.PlantId)
            .IsUnique()
            .HasFilter("trigger_code = 'registration'")
            .HasDatabaseName("ux_health_assessment_registration");
        builder.HasIndex(x => new { x.ConditionCode, x.AssessedAt })
            .IsDescending(false, true)
            .HasFilter("condition_code IS NOT NULL")
            .HasDatabaseName("ix_health_assessment_condition_time");

        builder.HasOne<PlantCondition>()
            .WithMany()
            .HasForeignKey(x => x.ConditionCode)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AiRun>()
            .WithMany()
            .HasForeignKey(x => x.AiRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<PlantPhoto>()
            .WithMany()
            .HasForeignKey(x => x.PhotoId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);
    }
}