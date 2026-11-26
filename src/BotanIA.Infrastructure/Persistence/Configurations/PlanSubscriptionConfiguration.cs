using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class PlanSubscriptionConfiguration : IEntityTypeConfiguration<PlanSubscription>
{
    public void Configure(EntityTypeBuilder<PlanSubscription> builder)
    {
        builder.ToTable("plan_subscription", "accounts");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.UserId).HasColumnName("user_id");
        builder.Property(x => x.PlanCode).HasColumnName("plan_code").HasMaxLength(50).HasDefaultValue("premium_monthly");
        builder.Property(x => x.DurationDays).HasColumnName("duration_days").HasDefaultValue(30);
        builder.Property(x => x.Amount).HasColumnName("amount").HasColumnType("decimal(10,2)");
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(50).HasDefaultValue("pending");
        builder.Property(x => x.MpPaymentId).HasColumnName("mp_payment_id").HasMaxLength(100);
        builder.Property(x => x.StartsAt).HasColumnName("starts_at");
        builder.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at");

        builder.HasCheckConstraint("ck_plan_subscription_status", "status IN ('pending', 'approved', 'rejected')");
        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .HasDatabaseName("ix_plan_subscription_user_created");
        builder.HasIndex(x => x.Status)
            .HasDatabaseName("ix_plan_subscription_status");
    }
}