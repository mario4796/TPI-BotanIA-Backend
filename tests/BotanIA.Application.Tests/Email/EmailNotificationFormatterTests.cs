using BotanIA.Application.Email;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Tests.Email;

public sealed class EmailNotificationFormatterTests
{
    [Fact]
    public void queElFormateoIndividualEscapeeHtmlYUseLinksHttpsEnProduccion()
    {
        var plantId = Guid.NewGuid();
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Riego <script>alert(1)</script>",
            Body = "Tu \"Monstera\" necesita agua & revisión.",
            Kind = "plant",
            TargetId = plantId,
            Icon = "water_drop",
            SourceType = "task",
            SourceId = Guid.NewGuid(),
            Priority = "urgent",
            ActionLabel = "Abrir ficha"
        };

        var (subject, html, text) = EmailNotificationFormatter.FormatSingleNotification(
            notification,
            "<b>Ana</b>",
            "https://botania.app",
            requireHttpsLinks: true);

        Assert.StartsWith("[URGENTE] ", subject);
        Assert.DoesNotContain("<script>", html);
        Assert.DoesNotContain("<b>Ana</b>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains($"https://botania.app/ficha/{plantId}", html);
        Assert.Contains("https://botania.app/perfil?seccion=notificaciones", html);
        Assert.Contains("[AVISO URGENTE]", text);
        Assert.Contains($"https://botania.app/ficha/{plantId}", text);
    }

    [Fact]
    public void queEnProduccionBloqueeLinksHttpOLocalhost()
    {
        Assert.Null(EmailNotificationFormatter.TryBuildPublicUrl("/inicio", "http://botania.app", requireHttpsLinks: true));
        Assert.Null(EmailNotificationFormatter.TryBuildPublicUrl("/inicio", "https://localhost:4200", requireHttpsLinks: true));
        Assert.Equal(
            "http://localhost:4200/inicio",
            EmailNotificationFormatter.TryBuildPublicUrl("/inicio", "http://localhost:4200", requireHttpsLinks: false));
    }

    [Fact]
    public void queElDigestAgrupeMultiplesNotificacionesPriorizandoUrgentes()
    {
        var first = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Riego programado",
            Body = "Regá tu Pothos.",
            Kind = "plant",
            TargetId = Guid.NewGuid(),
            Icon = "water_drop",
            SourceType = "task",
            SourceId = Guid.NewGuid(),
            Priority = "normal",
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-10)
        };
        var urgent = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = first.UserId,
            Title = "¡Helada en curso!",
            Body = "Resguardá tu Jazmín.",
            Kind = "plant",
            TargetId = Guid.NewGuid(),
            Icon = "ac_unit",
            SourceType = "weather",
            SourceId = Guid.NewGuid(),
            Priority = "urgent",
            CreatedAt = DateTimeOffset.UtcNow
        };

        var (subject, html, text) = EmailNotificationFormatter.FormatDigestNotification(
            [first, urgent],
            "Julián",
            "https://botania.app",
            requireHttpsLinks: true);

        Assert.Equal("[URGENTE] Tenés 2 avisos nuevos en BotanIA", subject);
        Assert.Contains("Tenés 2 avisos pendientes", html);
        Assert.True(html.IndexOf("¡Helada en curso!", StringComparison.Ordinal) < html.IndexOf("Riego programado", StringComparison.Ordinal));
        Assert.Contains("[URGENTE] ¡Helada en curso!", text);
    }
}
