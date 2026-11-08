using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class InterestItemConfiguration : IEntityTypeConfiguration<InterestItem>
{
    public void Configure(EntityTypeBuilder<InterestItem> builder)
    {
        builder.ToTable("interest_item", "garden");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Warnings)
            .HasColumnType("text[]")
            .HasDefaultValueSql("'{}'::text[]");
        builder.Property(item => item.Confidence).HasDefaultValue("baja");
        builder.Property(item => item.WaterDemand).HasDefaultValue("desconocida");
        builder.HasCheckConstraint(
            "ck_interest_item_common_name_not_blank",
            "btrim(common_name) <> ''");
        builder.HasCheckConstraint(
            "ck_interest_item_confidence",
            "confidence IN ('alta', 'media', 'baja')");
        builder.HasCheckConstraint(
            "ck_interest_item_water_demand",
            "water_demand IN ('baja', 'media', 'alta', 'desconocida')");
        builder.HasIndex(item => new { item.OwnerUserId, item.CreatedAt })
            .HasDatabaseName("ix_interest_item_owner_created");
        builder.HasIndex(item => new
        {
            item.OwnerUserId,
            item.CommonName,
            item.ScientificName
        }).HasDatabaseName("ux_interest_item_owner_plant");
        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(item => item.OwnerUserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
