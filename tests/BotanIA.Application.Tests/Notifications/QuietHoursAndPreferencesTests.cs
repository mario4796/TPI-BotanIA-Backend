using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plans;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Notifications;

public sealed class QuietHoursAndPreferencesTests
{
    [Fact]
    public void queElHorarioTranquiloNocturnoRespeteLaZonaHorariaYElOverrideUrgente()
    {
        var prefs = new NotificationPreferences
        {
            QuietHoursEnabled = true,
            QuietFrom = new TimeOnly(22, 0),
            QuietTo = new TimeOnly(8, 0),
            UrgentOverride = true
        };

        // 02:30 UTC -> 23:30 ART (dentro de 22:00 - 08:00)
        var nightArtUtc = new DateTimeOffset(2026, 11, 13, 2, 30, 0, TimeSpan.Zero);
        Assert.True(QuietHoursEvaluator.ShouldDeferTelegram(prefs, "America/Argentina/Buenos_Aires", "normal", nightArtUtc));
        Assert.False(QuietHoursEvaluator.ShouldDeferTelegram(prefs, "America/Argentina/Buenos_Aires", "urgent", nightArtUtc));
        Assert.True(QuietHoursEvaluator.ShouldDefer(prefs, "America/Argentina/Buenos_Aires", "normal", nightArtUtc));
        Assert.False(QuietHoursEvaluator.ShouldDefer(prefs, "America/Argentina/Buenos_Aires", "urgent", nightArtUtc));

        // 15:00 UTC -> 12:00 ART (fuera del horario tranquilo)
        var noonArtUtc = new DateTimeOffset(2026, 11, 13, 15, 0, 0, TimeSpan.Zero);
        Assert.False(QuietHoursEvaluator.ShouldDeferTelegram(prefs, "America/Argentina/Buenos_Aires", "normal", noonArtUtc));
        Assert.False(QuietHoursEvaluator.ShouldDefer(prefs, "America/Argentina/Buenos_Aires", "normal", noonArtUtc));

        prefs.UrgentOverride = false;
        Assert.True(QuietHoursEvaluator.ShouldDeferTelegram(prefs, "America/Argentina/Buenos_Aires", "urgent", nightArtUtc));
        Assert.True(QuietHoursEvaluator.ShouldDefer(prefs, "America/Argentina/Buenos_Aires", "urgent", nightArtUtc));
    }

    [Fact]
    public void queElMapeadorAsigneLasSeisCategoriasCorrectamente()
    {
        Assert.Equal(NotificationCategories.Weather, NotificationCategoryMapper.Map(WithSource("weather", "cloud", "Lluvia")));
        Assert.Equal(NotificationCategories.Sensors, NotificationCategoryMapper.Map(WithSource("sensor", "sensors", "Humedad")));
        Assert.Equal(NotificationCategories.PlantRisks, NotificationCategoryMapper.Map(WithSource("diagnosis", "warning", "Riesgo")));
        Assert.Equal(NotificationCategories.PlantRisks, NotificationCategoryMapper.Map(WithSource("outbreak", "warning", "Posible foco de Oídio")));
        Assert.Equal(NotificationCategories.Watering, NotificationCategoryMapper.Map(WithSource("task", "water_drop", "Riego"), "water"));
        Assert.Equal(NotificationCategories.Maintenance, NotificationCategoryMapper.Map(WithSource("task", "content_cut", "Poda"), "prune"));
    }

    [Fact]
    public async Task queAlGuardarPreferenciasValideHorasYPersistaLasCategorias()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "fede@botania.test",
            PasswordHash = "hash",
            DisplayName = "Fede",
            PlanTier = "premium",
            TelegramChatId = 1001L,
            TelegramUsername = "fede_tpi"
        };

        NotificationPreferences? added = null;
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var prefsRepo = new Mock<INotificationPreferencesRepository>();
        prefsRepo.Setup(r => r.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync((NotificationPreferences?)null);
        prefsRepo.Setup(r => r.AddAsync(It.IsAny<NotificationPreferences>(), It.IsAny<CancellationToken>()))
            .Callback<NotificationPreferences, CancellationToken>((p, _) => added = p)
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>();
        var service = new NotificationPreferencesService(users.Object, prefsRepo.Object, uow.Object);

        var updated = await service.UpdateMineAsync(user.Id, new UpdateNotificationPreferencesDto(
            TelegramEnabled: true,
            EmailEnabled: false,
            QuietHoursEnabled: true,
            QuietFrom: "23:15",
            QuietTo: "07:30",
            UrgentOverride: false,
            Categories:
            [
                new NotificationCategoryPreferenceDto(NotificationCategories.Watering, true, false, true)
            ]));

        Assert.NotNull(updated);
        Assert.True(updated.TelegramEnabled);
        Assert.False(updated.EmailEnabled);
        Assert.Equal("23:15", updated.QuietFrom);
        Assert.Equal("07:30", updated.QuietTo);
        Assert.False(updated.UrgentOverride);
        Assert.NotNull(added);
        Assert.Equal(6, added!.Categories.Count);
        Assert.True(added.Categories.Single(c => c.Category == NotificationCategories.Watering).TelegramEnabled);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queUsuarioFreemiumNoPuedaHabilitarTelegramEnPreferenciasPeroSiEditarOtrosCanales()
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            Email = "free@botania.test",
            PasswordHash = "hash",
            DisplayName = "Free",
            PlanTier = "freemium",
            TelegramChatId = 1001L
        };
        var users = new Mock<IAppUserRepository>();
        users.Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var prefsRepo = new Mock<INotificationPreferencesRepository>();
        prefsRepo.Setup(r => r.GetByUserIdAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync((NotificationPreferences?)null);
        var uow = new Mock<IUnitOfWork>();
        var service = new NotificationPreferencesService(users.Object, prefsRepo.Object, uow.Object);

        await Assert.ThrowsAsync<PremiumFeatureRequiredException>(() =>
            service.UpdateMineAsync(user.Id, new UpdateNotificationPreferencesDto(
                TelegramEnabled: true,
                EmailEnabled: true,
                QuietHoursEnabled: true,
                QuietFrom: "22:00",
                QuietTo: "08:00",
                UrgentOverride: true,
                Categories: [])));

        var dto = await service.UpdateMineAsync(user.Id, new UpdateNotificationPreferencesDto(
            TelegramEnabled: false,
            EmailEnabled: true,
            QuietHoursEnabled: true,
            QuietFrom: "22:00",
            QuietTo: "08:00",
            UrgentOverride: true,
            Categories: [new NotificationCategoryPreferenceDto(NotificationCategories.Watering, true, true, false)]));

        Assert.NotNull(dto);
        Assert.False(dto!.TelegramEnabled);
        Assert.True(dto.EmailEnabled);
    }

    private static Notification WithSource(string sourceType, string icon, string title) => new()
    {
        Id = Guid.NewGuid(),
        UserId = Guid.NewGuid(),
        SourceType = sourceType,
        SourceId = Guid.NewGuid(),
        Icon = icon,
        Title = title,
        Body = "Detalle",
        Kind = "plant",
        TargetId = Guid.NewGuid()
    };
}
