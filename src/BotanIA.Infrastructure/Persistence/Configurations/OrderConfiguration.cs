using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", "store");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SubtotalAmount).HasPrecision(10, 2);
        builder.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        builder.Property(x => x.DiscountAmount).HasPrecision(10, 2);
        builder.Property(x => x.TotalAmount).HasPrecision(10, 2);
        builder.Property(x => x.ShippingDistanceKm).HasPrecision(10, 2);
        builder.Property(x => x.ShippingAmount).HasPrecision(10, 2);

        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey(x => x.OrderId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
