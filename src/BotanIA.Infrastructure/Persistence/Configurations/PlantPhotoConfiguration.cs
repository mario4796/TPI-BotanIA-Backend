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

        builder.HasOne<Plant>()
            .WithMany()
            .HasForeignKey(x => x.PlantId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
