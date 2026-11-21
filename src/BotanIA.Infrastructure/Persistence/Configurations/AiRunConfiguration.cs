using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class AiRunConfiguration : IEntityTypeConfiguration<AiRun>
{
    public void Configure(EntityTypeBuilder<AiRun> builder)
    {
        builder.ToTable("ai_run", "guidance", table =>
        {
            table.HasCheckConstraint(
                "ck_ai_run_purpose",
                "purpose IN ('species_identification', 'diagnosis', 'follow_up', 'garden_evaluation')");
            table.HasCheckConstraint(
                "ck_ai_run_status",
                "status IN ('requested', 'running', 'completed', 'failed', 'invalid_response')");
            table.HasCheckConstraint(
                "ck_ai_run_confidence",
                "confidence IS NULL OR confidence BETWEEN 0 AND 1");
            table.HasCheckConstraint(
                "ck_ai_run_garden_evaluation_scope",
                "purpose <> 'garden_evaluation' OR (plant_id IS NULL AND location_id IS NOT NULL)");
            table.HasCheckConstraint(
                "ck_ai_run_context_hash_not_blank",
                "context_hash IS NULL OR btrim(context_hash) <> ''");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasDefaultValue("requested");
        builder.Property(x => x.Confidence).HasPrecision(5, 4);
        builder.Property(x => x.ValidatedResult).HasColumnType("jsonb");
        builder.Property(x => x.ContextSnapshotJson).HasColumnType("jsonb");
        builder.Property(x => x.ContextHash).HasMaxLength(64);
        builder.Property(x => x.PromptVersion).HasMaxLength(64);
        builder.Property(x => x.ContextVersion).HasMaxLength(64);

        builder.HasIndex(x => new { x.PlantId, x.RequestedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_ai_run_plant_requested");
        builder.HasIndex(x => new { x.LocationId, x.Purpose, x.RequestedAt })
            .IsDescending(false, false, true)
            .HasFilter("location_id IS NOT NULL")
            .HasDatabaseName("ix_ai_run_location_purpose_requested");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Location>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}