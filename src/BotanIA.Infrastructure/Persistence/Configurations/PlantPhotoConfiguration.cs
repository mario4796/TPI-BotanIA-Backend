using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PlantPhotoConfiguration : IEntityTypeConfiguration<PlantPhoto>
{
    public void Configure(EntityTypeBuilder<PlantPhoto> builder)
    {
        builder.ToTable("plant_photo", "garden");
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.Kind).HasDefaultValue("progress");
        
        builder.HasCheckConstraint("ck_plant_photo_storage_key_not_blank", "btrim(storage_key) <> ''");
        builder.HasCheckConstraint(
            "ck_plant_photo_kind",
            "kind IN ('profile', 'identification', 'diagnosis', 'progress')");
        
        builder.HasIndex(x => new { x.PlantId, x.CapturedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_plant_photo_plant_captured");
        
        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
