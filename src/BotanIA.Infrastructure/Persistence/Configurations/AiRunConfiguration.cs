using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class AiRunConfiguration : IEntityTypeConfiguration<AiRun>
{
    public void Configure(EntityTypeBuilder<AiRun> builder)
    {
        builder.ToTable("ai_run", "guidance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).HasDefaultValue("requested");
        builder.Property(x => x.Confidence).HasPrecision(5, 4);
        builder.Property(x => x.ValidatedResult).HasColumnType("jsonb");

        builder.HasCheckConstraint(
            "ck_ai_run_purpose",
            "purpose IN ('species_identification', 'diagnosis', 'follow_up')");
        builder.HasCheckConstraint(
            "ck_ai_run_status",
            "status IN ('requested', 'running', 'completed', 'failed', 'invalid_response')");
        builder.HasCheckConstraint(
            "ck_ai_run_confidence",
            "confidence IS NULL OR confidence BETWEEN 0 AND 1");

        builder.HasIndex(x => new { x.PlantId, x.RequestedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_ai_run_plant_requested");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}