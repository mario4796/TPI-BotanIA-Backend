using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Application.Tests.Email;

public sealed class EmailNotificationServiceTests
{
    [Fact]
    public async Task queAlProbarEmailConCanalPausadoNoEnvieYInformeAlUsuario()
    {
        var userId = Guid.NewGuid();
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { Id = userId, Email = "ana@botania.app", DisplayName = "Ana" });

        var prefs = new Mock<INotificationPreferencesRepository>();
        prefs.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotificationPreferences { UserId = userId, EmailEnabled = false });

        var sender = new Mock<IEmailSender>(MockBehavior.Strict);
        var service = new EmailNotificationService(
            users.Object,
            prefs.Object,
            sender.Object,
            Options.Create(new EmailOptions { Enabled = true, ApiKey = "re_test", FromAddress = "alertas@botania.app" }),
            TimeProvider.System,
            NullLogger<EmailNotificationService>.Instance);

        var result = await service.SendTestEmailAsync(userId);

        Assert.False(result.Success);
        Assert.Contains("pausado", result.Message);
        sender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlProbarEmailExitosamenteRetorneConfirmacion()
    {
        var userId = Guid.NewGuid();
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { Id = userId, Email = "ana@botania.app", DisplayName = "Ana" });

        var prefs = new Mock<INotificationPreferencesRepository>();
        prefs.Setup(r => r.GetByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NotificationPreferences { UserId = userId, EmailEnabled = true });

        var sender = new Mock<IEmailSender>();
        sender.Setup(s => s.SendAsync(
                It.Is<EmailMessage>(m => m.ToEmail == "ana@botania.app" && m.Subject.Contains("prueba")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.Sent, ProviderMessageId: "msg_123"));

        var service = new EmailNotificationService(
            users.Object,
            prefs.Object,
            sender.Object,
            Options.Create(new EmailOptions
            {
                Enabled = true,
                ApiKey = "re_test",
                FromAddress = "alertas@botania.app",
                FrontendBaseUrl = "https://botania.app",
                RequireHttpsLinks = true
            }),
            TimeProvider.System,
            NullLogger<EmailNotificationService>.Instance);

        var result = await service.SendTestEmailAsync(userId);

        Assert.True(result.Success);
        Assert.Contains("ana@botania.app", result.Message);
        sender.VerifyAll();
    }
}
