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
        builder.HasAlternateKey(x => new { x.Id, x.OwnerUserId })
            .HasName("ux_location_id_owner");

        builder.Property(x => x.CountryCode).HasMaxLength(2).IsFixedLength().HasDefaultValue("AR");
        builder.Property(x => x.Latitude).HasPrecision(9, 6);
        builder.Property(x => x.Longitude).HasPrecision(9, 6);
        builder.Property(x => x.TimeZone).HasDefaultValue("America/Argentina/Buenos_Aires");
        
        builder.HasCheckConstraint("ck_location_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint("ck_location_province_georef_id_not_blank", "btrim(province_georef_id) <> ''");
        builder.HasCheckConstraint("ck_location_province_not_blank", "btrim(province) <> ''");
        builder.HasCheckConstraint("ck_location_locality_georef_id_not_blank", "btrim(locality_georef_id) <> ''");
        builder.HasCheckConstraint("ck_location_city_not_blank", "btrim(city) <> ''");
        builder.HasCheckConstraint("ck_location_country_code_ar", "country_code = 'AR'");
        builder.HasCheckConstraint("ck_location_latitude", "latitude BETWEEN -90 AND 90");
        builder.HasCheckConstraint("ck_location_longitude", "longitude BETWEEN -180 AND 180");
        
        builder.HasIndex(x => x.OwnerUserId).HasDatabaseName("ix_location_owner");
        builder.HasIndex(x => new { x.ProvinceGeorefId, x.LocalityGeorefId })
            .HasDatabaseName("ix_location_georef");
        
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
