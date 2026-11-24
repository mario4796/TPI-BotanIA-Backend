using System.Net;
using System.Text;

namespace BotanIA.Application.Email;

/// <summary>Construye correos de seguridad y autenticación (ej. recuperación de contraseña).</summary>
public static class EmailAuthFormatter
{
    public static (string Subject, string HtmlBody, string TextBody)? FormatPasswordResetEmail(
        string? displayName,
        string resetToken,
        string? frontendBaseUrl,
        TimeSpan ttl,
        bool requireHttpsLinks = true)
    {
        var relativeRoute = $"/restablecer-contraseña?token={Uri.EscapeDataString(resetToken)}";
        var resetUrl = EmailNotificationFormatter.TryBuildPublicUrl(relativeRoute, frontendBaseUrl, requireHttpsLinks);
        if (resetUrl is null)
        {
            return null;
        }

        var minutes = Math.Max(1, (int)Math.Round(ttl.TotalMinutes));
        var subject = "Restablecé tu contraseña — BotanIA";
        var greeting = string.IsNullOrWhiteSpace(displayName)
            ? "¡Hola!"
            : $"¡Hola, {WebUtility.HtmlEncode(displayName.Trim())}!";

        var contentHtml = $"""
            <p style="margin:0 0 12px;color:#334155;font-size:15px;">{greeting}</p>
            <h2 style="margin:0 0 10px;color:#0f172a;font-size:20px;line-height:1.3;">Solicitud para restablecer tu contraseña</h2>
            <p style="margin:0 0 14px;color:#334155;font-size:15px;line-height:1.55;">
                Recibimos un pedido para cambiar la contraseña de tu cuenta en BotanIA. Hacé clic en el botón para elegir una nueva contraseña:
            </p>
            <p style="margin:22px 0;">
                <a href="{WebUtility.HtmlEncode(resetUrl)}" style="display:inline-block;padding:12px 20px;border-radius:10px;background:#0f766e;color:#ffffff;text-decoration:none;font-weight:600;">
                    Restablecer contraseña
                </a>
            </p>
            <p style="margin:0 0 10px;color:#475569;font-size:13px;line-height:1.5;">
                Este enlace es de un solo uso y vence en <strong>{minutes} minutos</strong>.
            </p>
            <p style="margin:0;color:#64748b;font-size:13px;line-height:1.5;">
                Si no solicitaste este cambio, podés ignorar este correo con tranquilidad: tu contraseña actual no fue modificada.
            </p>
            """;

        var html = EmailNotificationFormatter.WrapLayout(
            "Restablecé tu contraseña — BotanIA",
            contentHtml,
            preferencesUrl: null,
            customFooterHtml: "Correo automático de seguridad enviado por BotanIA.");

        var text = new StringBuilder();
        text.AppendLine(string.IsNullOrWhiteSpace(displayName) ? "¡Hola!" : $"¡Hola, {displayName.Replace("\r", " ").Replace("\n", " ").Trim()}!");
        text.AppendLine();
        text.AppendLine("Recibimos un pedido para restablecer la contraseña de tu cuenta en BotanIA.");
        text.AppendLine($"Abrí este enlace dentro de los próximos {minutes} minutos (es de un solo uso):");
        text.AppendLine(resetUrl);
        text.AppendLine();
        text.AppendLine("Si no solicitaste este cambio, ignorá este correo. Tu contraseña actual sigue intacta.");

        return (subject, html, text.ToString());
    }
}
