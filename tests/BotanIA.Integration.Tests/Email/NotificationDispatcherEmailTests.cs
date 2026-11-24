using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Notifications;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Integration.Tests.Email;

public sealed class NotificationDispatcherEmailTests
{
    [Fact]
    public async Task queAgrupeMultiplesNotificacionesDelMismoUsuarioEnUnSoloDigest()
    {
        var userId = Guid.NewGuid();
        var user = ActiveUser(userId);
        var now = new DateTimeOffset(2026, 11, 22, 15, 0, 0, TimeSpan.Zero); // 12:00 ART

        var n1 = WeatherNotification(userId, "Lluvia 1");
        var n2 = WeatherNotification(userId, "Lluvia 2");

        var (dispatcher, emailSender, uow, _) = BuildDispatcher(
            user,
            new NotificationPreferences
            {
                UserId = userId,
                EmailEnabled = true,
                Categories = [new NotificationCategoryPreference { UserId = userId, Category = NotificationCategories.Weather, EmailEnabled = true, PushEnabled = false }]
            },
            recentSentCount: 0,
            now: now);

        emailSender.Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.Sent, "msg_1"));

        await dispatcher.DispatchBatchAsync([new(n1), new(n2)]);

        emailSender.Verify(s => s.SendAsync(
            It.Is<EmailMessage>(m => m.ToEmail == user.Email && m.Subject.Contains("2 avisos")),
            It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(n1.SentViaEmail);
        Assert.True(n2.SentViaEmail);
        Assert.Equal(now, n1.EmailSentAt);
        Assert.Equal(now, n2.EmailSentAt);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queElAntiSpamDifieraNormalesCuandoAlcanzaElLimiteDeLaVentanaPeroPermitaUrgentes()
    {
        var userId = Guid.NewGuid();
        var user = ActiveUser(userId);
        var now = new DateTimeOffset(2026, 11, 22, 15, 0, 0, TimeSpan.Zero);

        var normalNotif = SensorNotification(userId, "normal");
        var (dispatcherNormal, senderNormal, _, _) = BuildDispatcher(
            user,
            new NotificationPreferences
            {
                UserId = userId,
                EmailEnabled = true,
                Categories = [new NotificationCategoryPreference { UserId = userId, Category = NotificationCategories.Sensors, EmailEnabled = true, PushEnabled = false }]
            },
            recentSentCount: 3,
            now: now);

        await dispatcherNormal.DispatchBatchAsync([new(normalNotif)]);

        senderNormal.Verify(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.False(normalNotif.SentViaEmail);

        var urgentNotif = SensorNotification(userId, "urgent");
        var (dispatcherUrgent, senderUrgent, _, _) = BuildDispatcher(
            user,
            new NotificationPreferences
            {
                UserId = userId,
                EmailEnabled = true,
                Categories = [new NotificationCategoryPreference { UserId = userId, Category = NotificationCategories.Sensors, EmailEnabled = true, PushEnabled = false }]
            },
            recentSentCount: 3,
            now: now);
        senderUrgent.Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.Sent, "msg_urgent"));

        await dispatcherUrgent.DispatchBatchAsync([new(urgentNotif)]);

        senderUrgent.Verify(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.True(urgentNotif.SentViaEmail);
    }

    [Fact]
    public async Task queAnteFalloPermanenteCorteReintentosYAnteTransitorioIncrementeIntentos()
    {
        var userId = Guid.NewGuid();
        var user = ActiveUser(userId);
        var now = new DateTimeOffset(2026, 11, 22, 15, 0, 0, TimeSpan.Zero);

        var permNotif = WeatherNotification(userId, "Permanente");
        var (dPerm, sPerm, _, _) = BuildDispatcher(user, null, recentSentCount: 0, now: now);
        sPerm.Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.PermanentFailure, ErrorMessage: "Invalid address"));

        await dPerm.DispatchAsync(permNotif);

        Assert.False(permNotif.SentViaEmail);
        Assert.Equal(3, permNotif.EmailAttempts);
        Assert.Equal("Invalid address", permNotif.EmailLastError);

        var transNotif = WeatherNotification(userId, "Transitorio");
        var (dTrans, sTrans, _, notifRepo) = BuildDispatcher(user, null, recentSentCount: 0, now: now);
        sTrans.SetupSequence(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.TransientFailure, ErrorMessage: "Timeout"))
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.Sent, "msg_retry"));

        await dTrans.DispatchAsync(transNotif);
        Assert.False(transNotif.SentViaEmail);
        Assert.Equal(1, transNotif.EmailAttempts);

        notifRepo.Setup(r => r.ListPendingEmailAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync([transNotif]);

        var flushed = await dTrans.FlushPendingEmailAsync();
        Assert.Equal(1, flushed);
        Assert.True(transNotif.SentViaEmail);
    }

    [Fact]
    public async Task queRespeteHorarioTranquiloYPreferenciaGlobalDesactivada()
    {
        var userId = Guid.NewGuid();
        var user = ActiveUser(userId);
        var nightArt = new DateTimeOffset(2026, 11, 22, 2, 0, 0, TimeSpan.Zero); // 23:00 ART

        var nightNotif = WeatherNotification(userId, "Normal de noche");
        var (dNight, sNight, _, _) = BuildDispatcher(
            user,
            new NotificationPreferences
            {
                UserId = userId,
                EmailEnabled = true,
                QuietHoursEnabled = true,
                QuietFrom = new TimeOnly(22, 0),
                QuietTo = new TimeOnly(8, 0),
                UrgentOverride = true
            },
            recentSentCount: 0,
            now: nightArt);

        await dNight.DispatchAsync(nightNotif);
        sNight.Verify(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);

        var noonArt = new DateTimeOffset(2026, 11, 22, 15, 0, 0, TimeSpan.Zero);
        var disabledNotif = WeatherNotification(userId, "Email apagado");
        var (dOff, sOff, _, _) = BuildDispatcher(
            user,
            new NotificationPreferences { UserId = userId, EmailEnabled = false },
            recentSentCount: 0,
            now: noonArt);

        await dOff.DispatchAsync(disabledNotif);
        sOff.Verify(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static (
        NotificationDispatcher Dispatcher,
        Mock<IEmailSender> EmailSender,
        Mock<IUnitOfWork> UnitOfWork,
        Mock<INotificationRepository> NotificationRepo)
        BuildDispatcher(
            AppUser user,
            NotificationPreferences? prefs,
            int recentSentCount,
            DateTimeOffset now)
    {
        var usersRepo = new Mock<IAppUserRepository>();
        usersRepo.Setup(r => r.GetByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, AppUser> { [user.Id] = user });

        var notifRepo = new Mock<INotificationRepository>();
        notifRepo.Setup(r => r.GetRecentEmailCountsByUserIdsAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, int> { [user.Id] = recentSentCount });

        var prefsRepo = new Mock<INotificationPreferencesRepository>();
        prefsRepo.Setup(r => r.GetByUserIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(prefs is null
                ? new Dictionary<Guid, NotificationPreferences>()
                : new Dictionary<Guid, NotificationPreferences> { [user.Id] = prefs });

        var pushService = new Mock<IPushNotificationService>();
        var telegramClient = new Mock<ITelegramBotClient>();
        var emailSender = new Mock<IEmailSender>();
        var uow = new Mock<IUnitOfWork>();
        var clock = new FixedTimeProvider(now);

        var dispatcher = new NotificationDispatcher(
            usersRepo.Object,
            notifRepo.Object,
            prefsRepo.Object,
            pushService.Object,
            telegramClient.Object,
            emailSender.Object,
            uow.Object,
            Options.Create(new TelegramOptions { Enabled = false }),
            Options.Create(new EmailOptions
            {
                Enabled = true,
                BaseUrl = "https://api.resend.com",
                ApiKey = "re_test",
                FromAddress = "alertas@botania.app",
                FrontendBaseUrl = "https://botania.app",
                MaxAutomaticEmailsPerWindow = 3,
                AntiSpamWindowMinutes = 60,
                RequireHttpsLinks = true
            }),
            clock,
            NullLogger<NotificationDispatcher>.Instance);

        return (dispatcher, emailSender, uow, notifRepo);
    }

    private static AppUser ActiveUser(Guid userId) => new()
    {
        Id = userId,
        Email = "ana@botania.app",
        PasswordHash = "hash",
        DisplayName = "Ana",
        TimeZone = "America/Argentina/Buenos_Aires"
    };

    private static Notification WeatherNotification(Guid userId, string title) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Title = title,
        Body = "Detalle climático",
        Kind = "plant",
        TargetId = Guid.NewGuid(),
        Icon = "cloud",
        SourceType = "weather",
        SourceId = Guid.NewGuid(),
        Priority = "normal",
        CreatedAt = DateTimeOffset.UtcNow
    };

    private static Notification SensorNotification(Guid userId, string priority) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        Title = "Humedad crítica",
        Body = "Sensor fuera de rango.",
        Kind = "device",
        TargetId = Guid.NewGuid(),
        Icon = "sensors",
        SourceType = "sensor",
        SourceId = Guid.NewGuid(),
        Priority = priority,
        CreatedAt = DateTimeOffset.UtcNow
    };

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
