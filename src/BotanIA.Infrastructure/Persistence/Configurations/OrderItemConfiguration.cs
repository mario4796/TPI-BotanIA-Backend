using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", "store");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.OriginalUnitPrice).HasPrecision(10, 2);
        builder.Property(x => x.UnitPrice).HasPrecision(10, 2);
    }
}
