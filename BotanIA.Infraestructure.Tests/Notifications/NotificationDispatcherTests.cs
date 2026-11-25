using BotanIA.Application.Email;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace BotanIA.Infraestructure.Tests.Notifications;

public sealed class NotificationDispatcherTests
{
    [Fact]
    public async Task queEnHorarioTranquiloDifieraTelegramYLoEnvieCuandoFinalice()
    {
        var userId = Guid.NewGuid();
        var user = new AppUser
        {
            Id = userId,
            Email = "fede@botania.test",
            PasswordHash = "x",
            DisplayName = "Fede",
            PlanTier = "premium",
            TimeZone = "America/Argentina/Buenos_Aires",
            TelegramChatId = 777L
        };
        var prefs = new NotificationPreferences
        {
            UserId = userId,
            TelegramEnabled = true,
            QuietHoursEnabled = true,
            QuietFrom = new TimeOnly(22, 0),
            QuietTo = new TimeOnly(8, 0),
            UrgentOverride = true,
            Categories =
            [
                new NotificationCategoryPreference
                {
                    UserId = userId,
                    Category = NotificationCategories.Watering,
                    PushEnabled = true,
                    EmailEnabled = false,
                    TelegramEnabled = true
                }
            ]
        };
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "Riego pendiente",
            Body = "Regar tu Helecho",
            Kind = "plant",
            TargetId = Guid.NewGuid(),
            Icon = "water_drop",
            SourceType = "task",
            SourceId = Guid.NewGuid(),
            Priority = "normal"
        };

        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, AppUser> { [userId] = user });

        var notifs = new Mock<INotificationRepository>();
        notifs.Setup(r => r.ListPendingTelegramAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync([notification]);

        var prefsRepo = new Mock<INotificationPreferencesRepository>();
        prefsRepo.Setup(r => r.GetByUserIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, NotificationPreferences> { [userId] = prefs });

        var push = new Mock<IPushNotificationService>();
        push.Setup(p => p.SendToUserAsync(userId, It.IsAny<PushNotificationMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var telegram = new Mock<ITelegramBotClient>();
        telegram.Setup(t => t.SendMessageAsync(777L, It.IsAny<string>(), It.IsAny<TelegramInlineButton?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramSendResult(TelegramSendOutcome.Sent));

        var uow = new Mock<IUnitOfWork>();
        var opts = Options.Create(new TelegramOptions { Enabled = true, BotToken = "tok", FrontendBaseUrl = "http://localhost:4200" });
        var emailSender = Mock.Of<IEmailSender>();
        var emailOpts = Options.Create(new EmailOptions { Enabled = false });

        // 02:00 UTC = 23:00 ART (horario tranquilo)
        var nightClock = new FixedClock(new DateTimeOffset(2026, 11, 13, 2, 0, 0, TimeSpan.Zero));
        var nightDispatcher = new NotificationDispatcher(
            users.Object, notifs.Object, prefsRepo.Object, push.Object, telegram.Object, emailSender, uow.Object, opts, emailOpts, nightClock, NullLogger<NotificationDispatcher>.Instance);

        await nightDispatcher.DispatchAsync(notification, "water");

        Assert.True(notification.SentViaPush);
        Assert.False(notification.SentViaTelegram);
        telegram.Verify(t => t.SendMessageAsync(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<TelegramInlineButton?>(), It.IsAny<CancellationToken>()), Times.Never);

        // 13:00 UTC = 10:00 ART (fuera de horario tranquilo) -> flush pendiente
        var morningClock = new FixedClock(new DateTimeOffset(2026, 11, 13, 13, 0, 0, TimeSpan.Zero));
        var morningDispatcher = new NotificationDispatcher(
            users.Object, notifs.Object, prefsRepo.Object, push.Object, telegram.Object, emailSender, uow.Object, opts, emailOpts, morningClock, NullLogger<NotificationDispatcher>.Instance);

        var flushed = await morningDispatcher.FlushPendingTelegramAsync();

        Assert.Equal(1, flushed);
        Assert.True(notification.SentViaTelegram);
        Assert.NotNull(notification.TelegramSentAt);
    }

    [Fact]
    public async Task queUsuarioFreemiumConTelegramVinculadoNoRecibaEnviosPorTelegram()
    {
        var userId = Guid.NewGuid();
        var user = new AppUser
        {
            Id = userId,
            Email = "free@botania.test",
            PasswordHash = "x",
            DisplayName = "Free",
            PlanTier = "freemium",
            TimeZone = "America/Argentina/Buenos_Aires",
            TelegramChatId = 777L
        };
        var prefs = new NotificationPreferences
        {
            UserId = userId,
            TelegramEnabled = true,
            QuietHoursEnabled = false,
            Categories =
            [
                new NotificationCategoryPreference
                {
                    UserId = userId,
                    Category = NotificationCategories.Watering,
                    PushEnabled = true,
                    EmailEnabled = false,
                    TelegramEnabled = true
                }
            ]
        };
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "Riego pendiente",
            Body = "Regar tu Helecho",
            Kind = "plant",
            TargetId = Guid.NewGuid(),
            Icon = "water_drop",
            SourceType = "task",
            SourceId = Guid.NewGuid(),
            Priority = "normal"
        };

        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, AppUser> { [userId] = user });
        var notifs = new Mock<INotificationRepository>();
        notifs.Setup(r => r.ListPendingTelegramAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync([notification]);
        var prefsRepo = new Mock<INotificationPreferencesRepository>();
        prefsRepo.Setup(r => r.GetByUserIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, NotificationPreferences> { [userId] = prefs });
        var push = new Mock<IPushNotificationService>();
        push.Setup(p => p.SendToUserAsync(userId, It.IsAny<PushNotificationMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var telegram = new Mock<ITelegramBotClient>(MockBehavior.Strict);
        var dispatcher = new NotificationDispatcher(
            users.Object, notifs.Object, prefsRepo.Object, push.Object, telegram.Object, Mock.Of<IEmailSender>(),
            new Mock<IUnitOfWork>().Object,
            Options.Create(new TelegramOptions { Enabled = true, BotToken = "tok", FrontendBaseUrl = "http://localhost:4200" }),
            Options.Create(new EmailOptions { Enabled = false }),
            new FixedClock(new DateTimeOffset(2026, 11, 13, 13, 0, 0, TimeSpan.Zero)),
            NullLogger<NotificationDispatcher>.Instance);

        await dispatcher.DispatchAsync(notification, "water");
        var flushed = await dispatcher.FlushPendingTelegramAsync();

        Assert.Equal(0, flushed);
        Assert.False(notification.SentViaTelegram);
        Assert.True(notification.SentViaPush);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
