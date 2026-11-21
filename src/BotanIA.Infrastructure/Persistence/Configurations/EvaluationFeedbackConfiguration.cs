using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class EvaluationFeedbackConfiguration : IEntityTypeConfiguration<EvaluationFeedback>
{
    public void Configure(EntityTypeBuilder<EvaluationFeedback> builder)
    {
        builder.ToTable("evaluation_feedback", "guidance", table =>
        {
            table.HasCheckConstraint(
                "ck_evaluation_feedback_usefulness",
                "usefulness IS NULL OR usefulness IN ('useful', 'partial', 'not_useful', 'unsure')");
            table.HasCheckConstraint(
                "ck_evaluation_feedback_action_taken",
                "action_taken IS NULL OR action_taken IN ('all', 'some', 'none', 'not_yet')");
            table.HasCheckConstraint(
                "ck_evaluation_feedback_observation_not_blank",
                "observation IS NULL OR btrim(observation) <> ''");
            table.HasCheckConstraint(
                "ck_evaluation_feedback_has_content",
                "usefulness IS NOT NULL OR action_taken IS NOT NULL OR (observation IS NOT NULL AND btrim(observation) <> '')");
        });
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Usefulness).HasMaxLength(32);
        builder.Property(x => x.ActionTaken).HasMaxLength(32);
        builder.Property(x => x.Observation).HasMaxLength(500);

        builder.HasIndex(x => new { x.EvaluationId, x.AuthorUserId, x.PlantId })
            .IsUnique()
            .HasFilter("plant_id IS NOT NULL")
            .HasDatabaseName("ux_evaluation_feedback_plant");
        builder.HasIndex(x => new { x.EvaluationId, x.AuthorUserId })
            .IsUnique()
            .HasFilter("plant_id IS NULL")
            .HasDatabaseName("ux_evaluation_feedback_garden");
        builder.HasIndex(x => new { x.PlantId, x.UpdatedAt })
            .IsDescending(false, true)
            .HasFilter("plant_id IS NOT NULL")
            .HasDatabaseName("ix_evaluation_feedback_plant_updated");
        builder.HasIndex(x => new { x.LocationId, x.UpdatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_evaluation_feedback_location_updated");
        builder.HasIndex(x => x.EvaluationId)
            .HasDatabaseName("ix_evaluation_feedback_evaluation");

        builder.HasOne<AiRun>()
            .WithMany()
            .HasForeignKey(x => x.EvaluationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Location>()
            .WithMany()
            .HasForeignKey(x => x.LocationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
