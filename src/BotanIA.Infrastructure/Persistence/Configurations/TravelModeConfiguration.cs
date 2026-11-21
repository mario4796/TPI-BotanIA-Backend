using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public class TravelModeConfiguration : IEntityTypeConfiguration<TravelMode>
{
    public void Configure(EntityTypeBuilder<TravelMode> builder)
    {
        builder.ToTable("travel_mode", "garden");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.UserId)
            .IsRequired();

        builder.Property(e => e.LocationId)
            .IsRequired();

        builder.Property(e => e.Token)
            .HasMaxLength(256) 
            .IsRequired();

        builder.Property(e => e.StartedAt)
            .IsRequired();

        builder.Property(e => e.EndsAt)
            .IsRequired();

        builder.Property(e => e.RevokedAt)
            .IsRequired(false); 
        builder.HasIndex(e => e.Token)
            .IsUnique()
            .HasDatabaseName("uq_travel_mode_token");

        builder.HasIndex(e => e.LocationId)
            .HasDatabaseName("ix_travel_mode_location_id");

        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("ix_travel_mode_user_id");

        builder.HasIndex(e => new { e.LocationId, e.RevokedAt, e.EndsAt })
            .HasDatabaseName("ix_travel_mode_active_by_location");

        builder.HasOne<Location>()
            .WithMany()
            .HasForeignKey(e => e.LocationId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
