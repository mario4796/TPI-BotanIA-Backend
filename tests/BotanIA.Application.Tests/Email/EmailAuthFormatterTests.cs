using BotanIA.Application.Email;

namespace BotanIA.Application.Tests.Email;

public sealed class EmailAuthFormatterTests
{
    [Fact]
    public void queElCorreoDeRecuperacionConstruyaLinkHttpsYEscapeeHtml()
    {
        var formatted = EmailAuthFormatter.FormatPasswordResetEmail(
            "<b>Ana</b>",
            "tok_abc123",
            "https://botania.app",
            TimeSpan.FromMinutes(30),
            requireHttpsLinks: true);

        Assert.NotNull(formatted);
        var (subject, html, text) = formatted!.Value;

        Assert.Contains("Restablecé tu contraseña", subject);
        Assert.DoesNotContain("<b>Ana</b>", html);
        Assert.Contains("&lt;b&gt;Ana&lt;/b&gt;", html);
        Assert.Contains("https://botania.app/restablecer-contrase%C3%B1a?token=tok_abc123", html);
        Assert.Contains("30 minutos", html);
        Assert.Contains("https://botania.app/restablecer-contrase%C3%B1a?token=tok_abc123", text);
    }

    [Fact]
    public void queEnProduccionRechaceFrontendUrlInseguroParaRecuperacion()
    {
        var formatted = EmailAuthFormatter.FormatPasswordResetEmail(
            "Ana",
            "tok_abc123",
            "http://botania.app",
            TimeSpan.FromMinutes(30),
            requireHttpsLinks: true);

        Assert.Null(formatted);
    }
}
