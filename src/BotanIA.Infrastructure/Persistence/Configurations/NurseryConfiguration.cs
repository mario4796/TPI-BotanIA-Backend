using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class NurseryConfiguration : IEntityTypeConfiguration<Nursery>
{
    public void Configure(EntityTypeBuilder<Nursery> builder)
    {
        builder.ToTable("nursery", "garden");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.GooglePlaceId).HasMaxLength(256);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint("ck_nursery_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint("ck_nursery_address_not_blank", "btrim(address_line) <> ''");
        builder.HasCheckConstraint("ck_nursery_hours_not_blank", "btrim(hours_label) <> ''");
        builder.HasCheckConstraint("ck_nursery_categories_not_blank", "btrim(categories) <> ''");
        builder.HasCheckConstraint("ck_nursery_latitude", "latitude BETWEEN -90 AND 90");
        builder.HasCheckConstraint("ck_nursery_longitude", "longitude BETWEEN -180 AND 180");

        builder.HasIndex(x => x.GooglePlaceId)
            .IsUnique()
            .HasFilter("google_place_id IS NOT NULL")
            .HasDatabaseName("ux_nursery_google_place");

        builder.HasMany(x => x.Reviews)
            .WithOne()
            .HasForeignKey(x => x.NurseryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
