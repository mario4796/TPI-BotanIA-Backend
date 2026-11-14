using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class NotificationCategoryPreferenceConfiguration : IEntityTypeConfiguration<NotificationCategoryPreference>
{
    public void Configure(EntityTypeBuilder<NotificationCategoryPreference> builder)
    {
        builder.ToTable("notification_category_preference", "inbox");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Category).IsRequired();
        builder.Property(x => x.PushEnabled).HasDefaultValue(true);
        builder.Property(x => x.EmailEnabled).HasDefaultValue(false);
        builder.Property(x => x.TelegramEnabled).HasDefaultValue(false);
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint(
            "ck_notification_category_preference_category",
            "category IN ('weather', 'plant_risks', 'watering', 'maintenance', 'sensors', 'weekly_summary')");

        builder.HasIndex(x => new { x.UserId, x.Category })
            .IsUnique()
            .HasDatabaseName("ux_notification_category_preference_user_category");

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("ix_notification_category_preference_user");
    }
}
