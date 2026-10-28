using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PushSubscriptionConfiguration : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("push_subscription", "inbox");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Endpoint)
            .IsRequired();

        builder.Property(x => x.P256dh)
            .IsRequired();

        builder.Property(x => x.Auth)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("now()");

        builder.HasIndex(x => x.Endpoint)
            .IsUnique()
            .HasDatabaseName("ux_push_subscription_endpoint");

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("ix_push_subscription_user");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
