using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BotanIA.Infrastructure.Persistence.Configurations;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", "inbox");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Priority).HasDefaultValue("normal");
        builder.Property(x => x.SentViaPush).HasDefaultValue(false);
        builder.Property(x => x.SentViaTelegram).HasDefaultValue(false);
        builder.Property(x => x.TelegramAttempts).HasDefaultValue(0);
        builder.Property(x => x.SentViaEmail).HasDefaultValue(false);
        builder.Property(x => x.EmailAttempts).HasDefaultValue(0);
        builder.Property(x => x.CreatedAt).HasDefaultValueSql("now()");

        builder.HasCheckConstraint("ck_notification_title_not_blank", "btrim(title) <> ''");
        builder.HasCheckConstraint("ck_notification_body_not_blank", "btrim(body) <> ''");
        builder.HasCheckConstraint("ck_notification_icon_not_blank", "btrim(icon) <> ''");
        builder.HasCheckConstraint(
            "ck_notification_kind",
            "kind IN ('plant', 'device', 'general')");
        builder.HasCheckConstraint(
            "ck_notification_target",
            """
            (kind = 'plant' AND target_id IS NOT NULL)
            OR (kind = 'device' AND target_id IS NOT NULL)
            OR (kind = 'general' AND target_id IS NULL)
            """);
        builder.HasCheckConstraint(
            "ck_notification_source_type",
            "source_type IN ('task', 'sensor', 'diagnosis', 'weather', 'system', 'outbreak')");
        builder.HasCheckConstraint(
            "ck_notification_priority",
            "priority IN ('normal', 'urgent')");
        builder.HasCheckConstraint(
            "ck_notification_action_label",
            "action_label IS NULL OR btrim(action_label) <> ''");
        builder.HasCheckConstraint(
            "ck_notification_telegram_attempts",
            "telegram_attempts >= 0");
        builder.HasCheckConstraint(
            "ck_notification_email_attempts",
            "email_attempts >= 0");

        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .IsDescending(false, true)
            .HasDatabaseName("ix_notification_user_created");

        builder.HasIndex(x => x.UserId)
            .HasFilter("read_at IS NULL")
            .HasDatabaseName("ix_notification_user_unread");

        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .IsDescending(false, true)
            .HasFilter("resolved_at IS NULL AND sent_via_telegram = false AND telegram_attempts < 3")
            .HasDatabaseName("ix_notification_telegram_pending");

        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .IsDescending(false, true)
            .HasFilter("resolved_at IS NULL AND sent_via_email = false AND email_attempts < 3")
            .HasDatabaseName("ix_notification_email_pending");

        builder.HasIndex(x => new { x.UserId, x.EmailSentAt })
            .IsDescending(false, true)
            .HasFilter("sent_via_email = true AND email_sent_at IS NOT NULL")
            .HasDatabaseName("ix_notification_user_email_sent");

        builder.HasIndex(x => new { x.UserId, x.SourceType, x.SourceId })
            .IsUnique()
            .HasDatabaseName("ux_notification_user_source");

        builder.HasIndex(x => new { x.TargetId, x.ExpectedAt })
            .IsUnique()
            .HasFilter("source_type = 'weather' AND expected_at IS NOT NULL AND resolved_at IS NULL")
            .HasDatabaseName("ux_notification_active_weather_forecast");

        builder.HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
