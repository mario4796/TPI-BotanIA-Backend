using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class NotificationPreferencesConfiguration : IEntityTypeConfiguration<NotificationPreferences>
{
    public void Configure(EntityTypeBuilder<NotificationPreferences> builder)
    {
        builder.ToTable("notification_preferences", "inbox");
        builder.HasKey(x => x.UserId);

        builder.Property(x => x.TelegramEnabled).HasDefaultValue(false);
        builder.Property(x => x.EmailEnabled).HasDefaultValue(true);
        builder.Property(x => x.QuietHoursEnabled).HasDefaultValue(true);
        builder.Property(x => x.QuietFrom).HasDefaultValue(new TimeOnly(22, 0));
        builder.Property(x => x.QuietTo).HasDefaultValue(new TimeOnly(8, 0));
        builder.Property(x => x.UrgentOverride).HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");

        builder.HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<NotificationPreferences>(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Categories)
            .WithOne()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
