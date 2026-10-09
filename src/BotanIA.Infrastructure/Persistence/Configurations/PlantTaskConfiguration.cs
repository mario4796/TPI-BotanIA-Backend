using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PlantTaskConfiguration : IEntityTypeConfiguration<PlantTask>
{
    public void Configure(EntityTypeBuilder<PlantTask> builder)
    {
        builder.ToTable("task", "garden");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Source).HasDefaultValue("user");
        builder.Property(x => x.Status).HasDefaultValue("pending");

        builder.HasCheckConstraint("ck_task_action_not_blank", "btrim(action_type) <> ''");
        builder.HasCheckConstraint("ck_task_title_not_blank", "btrim(title) <> ''");
        builder.HasCheckConstraint("ck_task_source", "source IN ('user', 'rule', 'recommendation')");
        builder.HasCheckConstraint(
            "ck_task_status",
            "status IN ('pending', 'completed', 'skipped', 'cancelled')");

        builder.HasIndex(x => new { x.PlantId, x.Status, x.DueAt })
            .HasDatabaseName("ix_task_plant_status_due");

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<CareEvent>()
            .WithMany()
            .HasForeignKey(x => x.CompletedByCareEventId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}