using System.Net;
using System.Text;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Email;

/// <summary>Construye correos HTML seguros y su versión en texto plano para alertas de BotanIA.</summary>
public static class EmailNotificationFormatter
{
    public static (string Subject, string HtmlBody, string TextBody) FormatSingleNotification(
        Notification notification,
        string? displayName,
        string? frontendBaseUrl,
        bool requireHttpsLinks = true)
    {
        var isUrgent = string.Equals(notification.Priority, "urgent", StringComparison.OrdinalIgnoreCase);
        var subjectPrefix = isUrgent ? "[URGENTE] " : string.Empty;
        var subject = $"{subjectPrefix}{SanitizeInlineText(notification.Title)} — BotanIA";

        var route = RouteFor(notification);
        var ctaLabel = string.IsNullOrWhiteSpace(notification.ActionLabel)
            ? "Ver en BotanIA"
            : notification.ActionLabel!.Trim();
        var ctaUrl = TryBuildPublicUrl(route, frontendBaseUrl, requireHttpsLinks);
        var preferencesUrl = TryBuildPublicUrl("/perfil?seccion=notificaciones", frontendBaseUrl, requireHttpsLinks);

        var greeting = string.IsNullOrWhiteSpace(displayName)
            ? "¡Hola!"
            : $"¡Hola, {Encode(displayName)}!";

        var badgeHtml = isUrgent
            ? "<span style=\"display:inline-block;padding:4px 10px;border-radius:999px;background:#fef3c7;color:#92400e;font-size:12px;font-weight:700;margin-bottom:12px;\">AVISO URGENTE</span><br/>"
            : string.Empty;

        var ctaHtml = ctaUrl is null
            ? string.Empty
            : $"<p style=\"margin:24px 0 0;\"><a href=\"{Encode(ctaUrl)}\" style=\"display:inline-block;padding:12px 20px;border-radius:10px;background:#1d4ed8;color:#ffffff;text-decoration:none;font-weight:600;\">{Encode(ctaLabel)}</a></p>";

        var contentHtml = $"""
            <p style="margin:0 0 12px;color:#334155;font-size:15px;">{greeting}</p>
            {badgeHtml}
            <h2 style="margin:0 0 10px;color:#0f172a;font-size:20px;line-height:1.3;">{Encode(notification.Title)}</h2>
            <p style="margin:0;color:#334155;font-size:15px;line-height:1.55;">{Encode(notification.Body)}</p>
            {ctaHtml}
            """;

        var html = WrapLayout("Alerta de BotanIA", contentHtml, preferencesUrl);

        var text = new StringBuilder();
        text.AppendLine(string.IsNullOrWhiteSpace(displayName) ? "¡Hola!" : $"¡Hola, {SanitizeInlineText(displayName)}!");
        text.AppendLine();
        if (isUrgent)
        {
            text.AppendLine("[AVISO URGENTE]");
        }
        text.AppendLine(SanitizeInlineText(notification.Title));
        text.AppendLine(notification.Body.Trim());
        if (ctaUrl is not null)
        {
            text.AppendLine();
            text.AppendLine($"{ctaLabel}: {ctaUrl}");
        }
        AppendTextFooter(text, preferencesUrl);

        return (subject, html, text.ToString());
    }

    public static (string Subject, string HtmlBody, string TextBody) FormatDigestNotification(
        IReadOnlyList<Notification> notifications,
        string? displayName,
        string? frontendBaseUrl,
        bool requireHttpsLinks = true)
    {
        if (notifications.Count == 1)
        {
            return FormatSingleNotification(notifications[0], displayName, frontendBaseUrl, requireHttpsLinks);
        }

        var ordered = notifications
            .OrderByDescending(n => string.Equals(n.Priority, "urgent", StringComparison.OrdinalIgnoreCase))
            .ThenBy(n => n.CreatedAt)
            .ToArray();

        var urgentCount = ordered.Count(n => string.Equals(n.Priority, "urgent", StringComparison.OrdinalIgnoreCase));
        var subject = urgentCount > 0
            ? $"[URGENTE] Tenés {ordered.Length} avisos nuevos en BotanIA"
            : $"Tenés {ordered.Length} avisos nuevos en BotanIA";

        var greeting = string.IsNullOrWhiteSpace(displayName)
            ? "¡Hola!"
            : $"¡Hola, {Encode(displayName)}!";

        var dashboardUrl = TryBuildPublicUrl("/inicio", frontendBaseUrl, requireHttpsLinks);
        var preferencesUrl = TryBuildPublicUrl("/perfil?seccion=notificaciones", frontendBaseUrl, requireHttpsLinks);

        var itemsHtml = new StringBuilder();
        var text = new StringBuilder();
        text.AppendLine(string.IsNullOrWhiteSpace(displayName) ? "¡Hola!" : $"¡Hola, {SanitizeInlineText(displayName)}!");
        text.AppendLine();
        text.AppendLine($"Resumen de tus {ordered.Length} avisos recientes:");
        text.AppendLine();

        foreach (var item in ordered)
        {
            var isUrgent = string.Equals(item.Priority, "urgent", StringComparison.OrdinalIgnoreCase);
            var itemUrl = TryBuildPublicUrl(RouteFor(item), frontendBaseUrl, requireHttpsLinks);
            var urgentPill = isUrgent
                ? "<span style=\"display:inline-block;padding:2px 8px;border-radius:999px;background:#fef3c7;color:#92400e;font-size:11px;font-weight:700;margin-right:6px;\">URGENTE</span>"
                : string.Empty;
            var linkHtml = itemUrl is null
                ? string.Empty
                : $"<p style=\"margin:8px 0 0;\"><a href=\"{Encode(itemUrl)}\" style=\"color:#0f766e;font-size:13px;font-weight:600;text-decoration:none;\">Abrir detalle →</a></p>";

            itemsHtml.Append($"""
                <li style="margin:0 0 12px;padding:14px;border:1px solid #e2e8f0;border-radius:10px;background:#f8fafc;">
                    <div style="margin:0 0 6px;">{urgentPill}<strong style="color:#0f172a;font-size:15px;">{Encode(item.Title)}</strong></div>
                    <p style="margin:0;color:#475569;font-size:14px;line-height:1.45;">{Encode(item.Body)}</p>
                    {linkHtml}
                </li>
                """);

            text.Append("- ");
            if (isUrgent)
            {
                text.Append("[URGENTE] ");
            }
            text.AppendLine(SanitizeInlineText(item.Title));
            text.AppendLine($"  {item.Body.Trim()}");
            if (itemUrl is not null)
            {
                text.AppendLine($"  {itemUrl}");
            }
        }

        var dashboardCta = dashboardUrl is null
            ? string.Empty
            : $"<p style=\"margin:20px 0 0;\"><a href=\"{Encode(dashboardUrl)}\" style=\"display:inline-block;padding:12px 20px;border-radius:10px;background:#0f766e;color:#ffffff;text-decoration:none;font-weight:600;\">Ir a mi panel en BotanIA</a></p>";

        var contentHtml = $"""
            <p style="margin:0 0 10px;color:#334155;font-size:15px;">{greeting}</p>
            <h2 style="margin:0 0 14px;color:#0f172a;font-size:20px;">Tenés {ordered.Length} avisos pendientes</h2>
            <ul style="list-style:none;padding:0;margin:0;">{itemsHtml}</ul>
            {dashboardCta}
            """;

        if (dashboardUrl is not null)
        {
            text.AppendLine();
            text.AppendLine($"Ir a mi panel: {dashboardUrl}");
        }
        AppendTextFooter(text, preferencesUrl);

        return (subject, WrapLayout("Resumen de avisos — BotanIA", contentHtml, preferencesUrl), text.ToString());
    }

    public static (string Subject, string HtmlBody, string TextBody) FormatManualTestEmail(
        string? displayName,
        string? frontendBaseUrl,
        DateTimeOffset now,
        bool requireHttpsLinks = true)
    {
        var subject = "BotanIA — Correo de prueba";
        var sentArt = now.ToOffset(TimeSpan.FromHours(-3)).ToString("dd/MM/yyyy HH:mm");
        var preferencesUrl = TryBuildPublicUrl("/perfil?seccion=notificaciones", frontendBaseUrl, requireHttpsLinks);

        var greeting = string.IsNullOrWhiteSpace(displayName)
            ? "¡Hola!"
            : $"¡Hola, {Encode(displayName)}!";

        var ctaHtml = preferencesUrl is null
            ? string.Empty
            : $"<p style=\"margin:22px 0 0;\"><a href=\"{Encode(preferencesUrl)}\" style=\"display:inline-block;padding:12px 20px;border-radius:10px;background:#0f766e;color:#ffffff;text-decoration:none;font-weight:600;\">Administrar mis alertas</a></p>";

        var contentHtml = $"""
            <p style="margin:0 0 12px;color:#334155;font-size:15px;">{greeting}</p>
            <h2 style="margin:0 0 10px;color:#0f172a;font-size:20px;">Tu correo está conectado a BotanIA</h2>
            <p style="margin:0 0 12px;color:#334155;font-size:15px;line-height:1.55;">
                Vas a recibir avisos de riego, alertas climáticas y estado de sensores según las preferencias de tu perfil.
            </p>
            <p style="margin:0;color:#64748b;font-size:13px;">Enviado manualmente el {Encode(sentArt)} (ART).</p>
            {ctaHtml}
            """;

        var html = WrapLayout("Correo de prueba — BotanIA", contentHtml, preferencesUrl);

        var text = new StringBuilder();
        text.AppendLine(string.IsNullOrWhiteSpace(displayName) ? "¡Hola!" : $"¡Hola, {SanitizeInlineText(displayName)}!");
        text.AppendLine();
        text.AppendLine("Tu correo está conectado correctamente a BotanIA.");
        text.AppendLine("Vas a recibir avisos de riego, alertas climáticas y estado de sensores según tus preferencias.");
        text.AppendLine($"Enviado manualmente el {sentArt} (ART).");
        AppendTextFooter(text, preferencesUrl);

        return (subject, html, text.ToString());
    }

    public static string? TryBuildPublicUrl(
        string relativeRoute,
        string? frontendBaseUrl,
        bool requireHttpsLinks = true)
    {
        if (string.IsNullOrWhiteSpace(frontendBaseUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(frontendBaseUrl.TrimEnd('/') + relativeRoute, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (requireHttpsLinks)
        {
            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || uri.IsLoopback)
            {
                return null;
            }
        }
        else if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                 && !string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return uri.AbsoluteUri;
    }

    private static string RouteFor(Notification notification) => notification.Kind switch
    {
        "plant" when notification.TargetId.HasValue => $"/ficha/{notification.TargetId}",
        "device" => "/dispositivos",
        _ => "/inicio"
    };

    private static string Encode(string? value) =>
        WebUtility.HtmlEncode(value?.Trim() ?? string.Empty);

    private static string SanitizeInlineText(string? value) =>
        (value ?? string.Empty).Replace("\r", " ").Replace("\n", " ").Trim();

    internal static string WrapLayout(string preheader, string bodyHtml, string? preferencesUrl, string? customFooterHtml = null)
    {
        var footerLink = customFooterHtml
            ?? (preferencesUrl is null
                ? "Podés administrar qué correos recibís desde <strong>Perfil → Notificaciones</strong>."
                : $"Podés ajustar o pausar estos avisos desde <a href=\"{Encode(preferencesUrl)}\" style=\"color:#0f766e;\">Perfil → Notificaciones</a>.");

        return $"""
            <!DOCTYPE html>
            <html lang="es">
            <head><meta charset="utf-8" /><title>{Encode(preheader)}</title></head>
            <body style="margin:0;padding:24px 12px;background:#f1f5f9;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Arial,sans-serif;">
              <div style="max-width:560px;margin:0 auto;background:#ffffff;border-radius:14px;border:1px solid #e2e8f0;overflow:hidden;">
                <div style="padding:18px 24px;background:#090f0c;color:#c3ec88;font-size:18px;font-weight:700;letter-spacing:0.3px;">
                  Botan<span style="color:#47c7da;">IA</span>
                </div>
                <div style="padding:24px;">
                  {bodyHtml}
                </div>
                <div style="padding:16px 24px;background:#f8fafc;border-top:1px solid #e2e8f0;color:#64748b;font-size:12px;line-height:1.5;">
                  {footerLink}
                </div>
              </div>
            </body>
            </html>
            """;
    }

    private static void AppendTextFooter(StringBuilder text, string? preferencesUrl)
    {
        text.AppendLine();
        text.AppendLine("---");
        text.AppendLine(preferencesUrl is null
            ? "Podés administrar tus avisos desde Perfil -> Notificaciones en BotanIA."
            : $"Configurar o pausar avisos: {preferencesUrl}");
    }
}
