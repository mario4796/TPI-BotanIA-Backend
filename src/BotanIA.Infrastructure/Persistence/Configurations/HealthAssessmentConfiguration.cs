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

        builder.HasCheckConstraint(
            "ck_health_assessment_status",
            "health_status IN ('healthy', 'recovering', 'stable', 'mild_stress', 'worsening', 'critical', 'unknown')");
        builder.HasCheckConstraint(
            "ck_health_assessment_source",
            "source IN ('human', 'rule', 'ai')");
        builder.HasCheckConstraint(
            "ck_health_assessment_confidence",
            "confidence IS NULL OR confidence BETWEEN 0 AND 1");

        builder.HasIndex(x => new { x.PlantId, x.AssessedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_health_assessment_plant_time");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<AiRun>()
            .WithMany()
            .HasForeignKey(x => x.AiRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}