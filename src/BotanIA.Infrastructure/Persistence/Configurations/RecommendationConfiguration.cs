using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class RecommendationConfiguration : IEntityTypeConfiguration<Recommendation>
{
    public void Configure(EntityTypeBuilder<Recommendation> builder)
    {
        builder.ToTable("recommendation", "guidance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Evidence).HasColumnType("jsonb");
        builder.Property(x => x.Status).HasDefaultValue("active");

        builder.HasCheckConstraint(
            "ck_recommendation_priority",
            "priority IN ('informational', 'attention', 'urgent')");
        builder.HasCheckConstraint("ck_recommendation_action_not_blank", "btrim(action_type) <> ''");
        builder.HasCheckConstraint(
            "ck_recommendation_status",
            "status IN ('active', 'accepted', 'dismissed', 'completed', 'expired')");

        builder.HasIndex(x => new { x.PlantId, x.Status, x.CreatedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_recommendation_plant_status_time");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<HealthAssessment>()
            .WithMany()
            .HasForeignKey(x => x.HealthAssessmentId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}