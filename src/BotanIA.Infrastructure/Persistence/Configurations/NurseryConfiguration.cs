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
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint("ck_nursery_name_not_blank", "btrim(name) <> ''");
        builder.HasCheckConstraint("ck_nursery_address_not_blank", "btrim(address_line) <> ''");
        builder.HasCheckConstraint("ck_nursery_hours_not_blank", "btrim(hours_label) <> ''");
        builder.HasCheckConstraint("ck_nursery_categories_not_blank", "btrim(categories) <> ''");
        builder.HasCheckConstraint("ck_nursery_latitude", "latitude BETWEEN -90 AND 90");
        builder.HasCheckConstraint("ck_nursery_longitude", "longitude BETWEEN -180 AND 180");

        builder.HasMany(x => x.Reviews)
            .WithOne()
            .HasForeignKey(x => x.NurseryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasData(
            Nursery(NurseryCatalog.EcoSemilla, "Vivero orgánico EcoSemilla", "Av. Santa Fe 3421, Palermo, CABA", -34.588700m, -58.415800m, "Abierto · cierra 19:30", "Plantas de interior,Sustratos y abonos"),
            Nursery(NurseryCatalog.LaRaiz, "Vivero La Raíz", "Honduras 4780, Palermo, CABA", -34.581000m, -58.436000m, "Abierto · cierra 18:30", "Plantas de interior,Macetas"),
            Nursery(NurseryCatalog.JardinSuministros, "Jardín botánico de suministros", "Gorriti 5120, Palermo, CABA", -34.606500m, -58.424500m, "Abierto · cierra 20:00", "Plantines de huerta,Semillas y tierra"),
            Nursery(NurseryCatalog.Belgrano, "Vivero Norte", "Av. Cabildo 2200, Belgrano, CABA", -34.562800m, -58.458000m, "Abierto · cierra 19:00", "Árboles,Plantas de exterior"),
            Nursery(NurseryCatalog.NuevaCordoba, "Vivero Nueva Córdoba", "Obispo Trejo 1200, Córdoba", -31.424000m, -64.186000m, "Abierto · cierra 19:00", "Plantas de interior,Sustratos y abonos"),
            Nursery(NurseryCatalog.GeneralPaz, "Vivero General Paz", "Av. Poeta Lugones 250, Córdoba", -31.410000m, -64.175000m, "Abierto · cierra 18:00", "Plantines de huerta"),
            Nursery(NurseryCatalog.Pichincha, "Vivero Pichincha", "San Martín 1400, Rosario", -32.948500m, -60.644000m, "Abierto · cierra 19:30", "Plantas de interior,Macetas"),
            Nursery(NurseryCatalog.Fisherton, "Vivero Fisherton", "Bv. Wilde 1800, Rosario", -32.930000m, -60.670000m, "Abierto · cierra 18:30", "Árboles,Semillas y tierra"));
    }

    private static Nursery Nursery(
        Guid id,
        string name,
        string address,
        decimal latitude,
        decimal longitude,
        string hours,
        string categories) => new()
        {
            Id = id,
            Name = name,
            AddressLine = address,
            Latitude = latitude,
            Longitude = longitude,
            HoursLabel = hours,
            Categories = categories,
            CreatedAt = new DateTimeOffset(2026, 9, 1, 12, 0, 0, TimeSpan.Zero)
        };
}