using System.Net;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Telegram;

/// <summary>Formatea mensajes HTML seguros y botones profundos para Telegram.</summary>
public static class TelegramMessageFormatter
{
    public static string Encode(string? value) =>
        WebUtility.HtmlEncode(value?.Trim() ?? string.Empty);

    public static (string Html, TelegramInlineButton? Button) FormatNotification(
        Notification notification,
        string? frontendBaseUrl)
    {
        var emoji = notification.Priority == "urgent"
            ? "🚨"
            : notification.SourceType switch
            {
                "weather" => "🌦️",
                "sensor" => "📡",
                "diagnosis" => "🩺",
                "outbreak" => "⚠️",
                _ => notification.Icon == "water_drop" ? "💧" : "🌱"
            };

        var priorityTag = notification.Priority == "urgent" ? " <b>[URGENTE]</b>" : string.Empty;
        var html = $"""
                    {emoji} <b>{Encode(notification.Title)}</b>{priorityTag}

                    {Encode(notification.Body)}
                    """;

        var route = notification.Kind switch
        {
            "plant" when notification.TargetId.HasValue => $"/ficha/{notification.TargetId}",
            "device" => "/dispositivos",
            _ => "/inicio"
        };

        var button = TryBuildPublicButton(
            string.IsNullOrWhiteSpace(notification.ActionLabel) ? "Abrir en BotanIA" : notification.ActionLabel!,
            route,
            frontendBaseUrl);

        return (html, button);
    }

    public static (string Html, TelegramInlineButton? Button) FormatManualTestMessage(
        string displayName,
        string botUsername,
        string? frontendBaseUrl,
        DateTimeOffset now)
    {
        var html = $"""
                    🌱 <b>BotanIA Alertas — Mensaje de prueba</b>

                    ¡Hola, <b>{Encode(displayName)}</b>! Tu cuenta está conectada correctamente con @{Encode(botUsername)}.
                    Vas a recibir avisos de riego, alertas climáticas y estado de sensores según tus preferencias.

                    <i>Enviado manualmente el {now.ToOffset(TimeSpan.FromHours(-3)):dd/MM/yyyy HH:mm} (ART).</i>
                    """;

        var button = TryBuildPublicButton("Ir a mi perfil en BotanIA", "/perfil?seccion=notificaciones", frontendBaseUrl);
        return (html, button);
    }

    public static (string Html, TelegramInlineButton? Button) FormatWelcomeMessage(
        string displayName,
        string? frontendBaseUrl)
    {
        var html = $"""
                    🌿 <b>¡Bienvenido a BotanIA Alertas, {Encode(displayName)}!</b>

                    Tu cuenta quedó vinculada correctamente. Ya activamos tus alertas por Telegram (podés personalizar qué categorías recibir y tu horario tranquilo desde <b>Perfil → Notificaciones</b>).

                    <b>Comandos útiles:</b>
                    /estado — Resumen de tus plantas, alertas y clima
                    /misplantas — Ver tus plantas activas
                    /ayuda — Listar todos los comandos
                    /desvincular — Desconectar este chat
                    """;

        var button = TryBuildPublicButton("Configurar alertas en BotanIA", "/perfil?seccion=notificaciones", frontendBaseUrl);
        return (html, button);
    }

    public static TelegramInlineButton? TryBuildPublicButton(
        string label,
        string relativeRoute,
        string? frontendBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(frontendBaseUrl))
        {
            return null;
        }

        if (!Uri.TryCreate(frontendBaseUrl.TrimEnd('/') + relativeRoute, UriKind.Absolute, out var uri))
        {
            return null;
        }

        // Telegram API rechaza botones inline con http:// o localhost/127.0.0.1.
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            || uri.IsLoopback)
        {
            return null;
        }

        return new TelegramInlineButton(label, uri.ToString());
    }
}
