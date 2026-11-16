using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PlantObservationConfiguration : IEntityTypeConfiguration<PlantObservation>
{
    public void Configure(EntityTypeBuilder<PlantObservation> builder)
    {
        builder.ToTable("plant_observation", "garden");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.HasCheckConstraint("ck_plant_observation_note", "btrim(note) <> ''");
        builder.HasIndex(x => new { x.HealthAssessmentId, x.CreatedAt })
            .HasDatabaseName("ix_plant_observation_assessment_time");
        builder.HasIndex(x => x.AuthorUserId)
            .HasDatabaseName("ix_plant_observation_author_user_id");
        builder.HasIndex(x => x.PlantId)
            .HasDatabaseName("ix_plant_observation_plant_id");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<HealthAssessment>()
            .WithMany()
            .HasForeignKey(x => x.HealthAssessmentId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}