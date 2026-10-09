using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("location", "garden");
        builder.HasKey(x => x.Id);
        
        builder.Property(x => x.CountryCode).HasMaxLength(2).IsFixedLength().HasDefaultValue("AR");
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.TimeZone).HasDefaultValue("America/Argentina/Buenos_Aires");
        
        builder.HasCheckConstraint("ck_location_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint(
            "ck_location_coordinates_complete",
            "(latitude IS NULL AND longitude IS NULL) OR (latitude IS NOT NULL AND longitude IS NOT NULL)");
        builder.HasCheckConstraint("ck_location_latitude", "latitude IS NULL OR latitude BETWEEN -90 AND 90");
        builder.HasCheckConstraint("ck_location_longitude", "longitude IS NULL OR longitude BETWEEN -180 AND 180");
        
        builder.HasIndex(x => x.OwnerUserId).HasDatabaseName("ix_location_owner");
        
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
