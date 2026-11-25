using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Application.Tests.Telegram;

public sealed class TelegramServiceTests
{
    private static IOptions<TelegramOptions> DefaultOptions(string baseUrl = "http://localhost:4200") =>
        Options.Create(new TelegramOptions
        {
            Enabled = true,
            BotToken = "123456:test-token",
            BotUsername = "@Botania_alertas_bot",
            WebhookSecret = "secret",
            FrontendBaseUrl = baseUrl
        });

    [Fact]
    public async Task queAlGenerarCodigoDeVinculacionGuardeCodigoTemporalYRetorneDeepLink()
    {
        var user = new AppUser { Id = Guid.NewGuid(), Email = "ana@botania.test", PasswordHash = "x", DisplayName = "Ana" };
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var prefs = new Mock<INotificationPreferencesRepository>();
        var client = new Mock<ITelegramBotClient>();
        var uow = new Mock<IUnitOfWork>();

        var service = new TelegramService(
            users.Object,
            prefs.Object,
            client.Object,
            uow.Object,
            DefaultOptions(),
            NullLogger<TelegramService>.Instance);

        var result = await service.GenerateLinkAsync(user.Id);

        Assert.NotNull(result);
        Assert.Equal("Botania_alertas_bot", result.BotUsername);
        Assert.Equal($"https://t.me/Botania_alertas_bot?start={result.Code}", result.DeepLink);
        Assert.Equal(result.Code, user.TelegramLinkCode);
        Assert.NotNull(user.TelegramLinkExpiresAt);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlRecibirStartConCodigoValidoVinculeCuentaYEnvieBienvenidaAutomatica()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "ana@botania.test",
            PasswordHash = "x",
            DisplayName = "Ana <Test>",
            PlanTier = "premium",
            TelegramLinkCode = "ABCD2345",
            TelegramLinkExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10)
        };
        NotificationPreferences? addedPrefs = null;
        string? sentHtml = null;

        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByTelegramLinkCodeAsync("ABCD2345", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        users.Setup(r => r.GetByTelegramChatIdAsync(987654321L, It.IsAny<CancellationToken>())).ReturnsAsync((AppUser?)null);

        var prefs = new Mock<INotificationPreferencesRepository>();
        prefs.Setup(r => r.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync((NotificationPreferences?)null);
        prefs.Setup(r => r.AddAsync(It.IsAny<NotificationPreferences>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationPreferences, CancellationToken>((p, _) => addedPrefs = p)
            .Returns(Task.CompletedTask);

        var client = new Mock<ITelegramBotClient>();
        client.Setup(c => c.SendMessageAsync(987654321L, It.IsAny<string>(), It.IsAny<TelegramInlineButton?>(), It.IsAny<CancellationToken>()))
            .Callback<long, string, TelegramInlineButton?, CancellationToken>((_, html, _, _) => sentHtml = html)
            .ReturnsAsync(new TelegramSendResult(TelegramSendOutcome.Sent));

        var uow = new Mock<IUnitOfWork>();
        var service = new TelegramService(
            users.Object,
            prefs.Object,
            client.Object,
            uow.Object,
            DefaultOptions(),
            NullLogger<TelegramService>.Instance);

        await service.ProcessUpdateAsync(new TelegramUpdate
        {
            UpdateId = 1,
            Message = new TelegramMessage
            {
                Chat = new TelegramChat { Id = 987654321L, Type = "private", Username = "ana_bot" },
                From = new TelegramFromUser { Id = 987654321L, Username = "ana_bot" },
                Text = "/start abcd2345"
            }
        });

        Assert.Equal(987654321L, user.TelegramChatId);
        Assert.Equal("ana_bot", user.TelegramUsername);
        Assert.Null(user.TelegramLinkCode);
        Assert.NotNull(addedPrefs);
        Assert.True(addedPrefs!.TelegramEnabled);
        Assert.Contains(addedPrefs.Categories, c => c.Category == NotificationCategories.Watering && c.TelegramEnabled);
        Assert.NotNull(sentHtml);
        Assert.Contains("Bienvenido a BotanIA Alertas, Ana &lt;Test&gt;", sentHtml);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlEnviarMensajeManualDePruebaInformeResultadoYDesvinculeSiFueBloqueado()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "ana@botania.test",
            PasswordHash = "x",
            DisplayName = "Ana",
            TelegramChatId = 12345L,
            TelegramUsername = "ana_ok"
        };
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var prefs = new Mock<INotificationPreferencesRepository>();
        var existingPrefs = NotificationPreferencesService.CreateDefaultEntity(user.Id, DateTimeOffset.UtcNow);
        existingPrefs.TelegramEnabled = true;
        prefs.Setup(r => r.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existingPrefs);

        var client = new Mock<ITelegramBotClient>();
        client.SetupSequence(c => c.SendMessageAsync(12345L, It.IsAny<string>(), It.IsAny<TelegramInlineButton?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramSendResult(TelegramSendOutcome.Sent))
            .ReturnsAsync(new TelegramSendResult(TelegramSendOutcome.BlockedOrNotFound, "Forbidden: bot was blocked"));

        var uow = new Mock<IUnitOfWork>();
        var service = new TelegramService(
            users.Object,
            prefs.Object,
            client.Object,
            uow.Object,
            DefaultOptions(),
            NullLogger<TelegramService>.Instance);

        var ok = await service.SendTestMessageAsync(user.Id);
        Assert.True(ok.Success);
        Assert.Contains("@ana_ok", ok.Message);

        var blocked = await service.SendTestMessageAsync(user.Id);
        Assert.False(blocked.Success);
        Assert.Null(user.TelegramChatId);
        Assert.False(existingPrefs.TelegramEnabled);
    }

    [Fact]
    public async Task queLosComandosMisPlantasYDesvincularConsultenPlantasYDesconectenElChat()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "ana@botania.test",
            PasswordHash = "x",
            DisplayName = "Ana",
            PlanTier = "premium",
            TelegramChatId = 555L
        };
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByTelegramChatIdAsync(555L, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var prefs = new Mock<INotificationPreferencesRepository>();
        prefs.Setup(r => r.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync((NotificationPreferences?)null);

        var plantRead = new Mock<IPlantReadRepository>();
        plantRead.Setup(r => r.GetSummariesByUserIdAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new PlantSummaryDto(
                    Guid.NewGuid(), "Monstera", "Costilla de Adán", "Monstera deliciosa",
                    "Interior", "Living", "mature", "indoor", null, null, null, null, DateTimeOffset.UtcNow)
            ]);

        var sentMessages = new List<string>();
        var client = new Mock<ITelegramBotClient>();
        client.Setup(c => c.SendMessageAsync(555L, It.IsAny<string>(), It.IsAny<TelegramInlineButton?>(), It.IsAny<CancellationToken>()))
            .Callback<long, string, TelegramInlineButton?, CancellationToken>((_, html, _, _) => sentMessages.Add(html))
            .ReturnsAsync(new TelegramSendResult(TelegramSendOutcome.Sent));

        var uow = new Mock<IUnitOfWork>();
        var service = new TelegramService(
            users.Object,
            prefs.Object,
            client.Object,
            uow.Object,
            DefaultOptions(),
            NullLogger<TelegramService>.Instance,
            plants: plantRead.Object);

        await service.ProcessUpdateAsync(new TelegramUpdate
        {
            Message = new TelegramMessage
            {
                Chat = new TelegramChat { Id = 555L, Type = "private" },
                Text = "/misplantas"
            }
        });

        Assert.Single(sentMessages);
        Assert.Contains("Monstera", sentMessages[0]);

        await service.ProcessUpdateAsync(new TelegramUpdate
        {
            Message = new TelegramMessage
            {
                Chat = new TelegramChat { Id = 555L, Type = "private" },
                Text = "/desvincular"
            }
        });

        Assert.Null(user.TelegramChatId);
        Assert.Equal(2, sentMessages.Count);
    }

    [Fact]
    public void queElFormateadorSoloGenereBotonInlineCuandoLaUrlPublicaEsHttps()
    {
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Riego pendiente",
            Body = "Regar tu planta",
            Kind = "plant",
            TargetId = Guid.NewGuid(),
            Icon = "water_drop",
            SourceType = "task",
            SourceId = Guid.NewGuid(),
            Priority = "normal"
        };

        var (_, localBtn) = TelegramMessageFormatter.FormatNotification(notification, "http://localhost:4200");
        Assert.Null(localBtn);

        var (_, prodBtn) = TelegramMessageFormatter.FormatNotification(notification, "https://botania.app");
        Assert.NotNull(prodBtn);
        Assert.Equal($"https://botania.app/ficha/{notification.TargetId}", prodBtn!.Url);
    }

    [Fact]
    public async Task queUsuarioFreemiumNoPuedaVincularNiConsultarComandosDeJardinPeroSiDesvincular()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "free@botania.test",
            PasswordHash = "x",
            DisplayName = "Free",
            PlanTier = "freemium",
            TelegramLinkCode = "FREE2345",
            TelegramLinkExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10)
        };

        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByTelegramLinkCodeAsync("FREE2345", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        users.Setup(r => r.GetByTelegramChatIdAsync(999L, It.IsAny<CancellationToken>())).ReturnsAsync(() => user.TelegramChatId == 999L ? user : null);

        var prefs = new Mock<INotificationPreferencesRepository>();
        prefs.Setup(r => r.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync((NotificationPreferences?)null);
        var sentMessages = new List<string>();
        var client = new Mock<ITelegramBotClient>();
        client.Setup(c => c.SendMessageAsync(999L, It.IsAny<string>(), It.IsAny<TelegramInlineButton?>(), It.IsAny<CancellationToken>()))
            .Callback<long, string, TelegramInlineButton?, CancellationToken>((_, html, _, _) => sentMessages.Add(html))
            .ReturnsAsync(new TelegramSendResult(TelegramSendOutcome.Sent));
        var uow = new Mock<IUnitOfWork>();

        var service = new TelegramService(
            users.Object, prefs.Object, client.Object, uow.Object, DefaultOptions(), NullLogger<TelegramService>.Instance);

        // /start bloqueado para freemium
        await service.ProcessUpdateAsync(new TelegramUpdate
        {
            Message = new TelegramMessage { Chat = new TelegramChat { Id = 999L, Type = "private" }, Text = "/start FREE2345" }
        });
        Assert.Null(user.TelegramChatId);
        Assert.Contains("Plan Premium", sentMessages[0]);

        // Simula usuario que bajó a freemium teniendo chat vinculado
        user.TelegramChatId = 999L;
        await service.ProcessUpdateAsync(new TelegramUpdate
        {
            Message = new TelegramMessage { Chat = new TelegramChat { Id = 999L, Type = "private" }, Text = "/estado" }
        });
        Assert.Contains("Plan Premium", sentMessages[1]);

        // /desvincular sigue habilitado
        await service.ProcessUpdateAsync(new TelegramUpdate
        {
            Message = new TelegramMessage { Chat = new TelegramChat { Id = 999L, Type = "private" }, Text = "/desvincular" }
        });
        Assert.Null(user.TelegramChatId);
    }
}
