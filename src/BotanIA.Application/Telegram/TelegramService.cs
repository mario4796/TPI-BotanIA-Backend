using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Climate;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Application.Telegram;

public sealed class TelegramService(
    IAppUserRepository users,
    INotificationPreferencesRepository preferencesRepository,
    ITelegramBotClient botClient,
    IUnitOfWork unitOfWork,
    IOptions<TelegramOptions> options,
    ILogger<TelegramService> logger,
    INotificationRepository? notifications = null,
    IPlantReadRepository? plants = null,
    ILocationRepository? locations = null,
    IWeatherService? weather = null) : ITelegramService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private static readonly TimeSpan LinkCodeTtl = TimeSpan.FromMinutes(15);

    private static readonly string[] DefaultTelegramCategories =
    [
        NotificationCategories.Weather,
        NotificationCategories.PlantRisks,
        NotificationCategories.Watering,
        NotificationCategories.Maintenance,
        NotificationCategories.Sensors
    ];

    public async Task<TelegramLinkResponseDto?> GenerateLinkAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var code = GenerateLinkCode();
        var expiresAt = now.Add(LinkCodeTtl);

        user.TelegramLinkCode = code;
        user.TelegramLinkExpiresAt = expiresAt;
        user.UpdatedAt = now;

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var botUsername = options.Value.NormalizedBotUsername;
        var deepLink = $"https://t.me/{botUsername}?start={code}";

        return new TelegramLinkResponseDto(code, botUsername, deepLink, expiresAt);
    }

    public async Task<bool> UnlinkAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        await ClearTelegramLinkAsync(user, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<TelegramTestResponseDto> SendTestMessageAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null || !user.TelegramChatId.HasValue)
        {
            return new TelegramTestResponseDto(
                false,
                "Primero vinculá tu cuenta con @Botania_alertas_bot para enviar un mensaje de prueba.");
        }

        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return new TelegramTestResponseDto(
                false,
                "El bot de Telegram no está configurado en el servidor todavía.");
        }

        var (html, button) = TelegramMessageFormatter.FormatManualTestMessage(
            user.DisplayName,
            settings.NormalizedBotUsername,
            settings.FrontendBaseUrl,
            DateTimeOffset.UtcNow);

        var sendResult = await botClient.SendMessageAsync(
            user.TelegramChatId.Value,
            html,
            button,
            cancellationToken);

        if (sendResult.Outcome == TelegramSendOutcome.Sent)
        {
            var handle = string.IsNullOrWhiteSpace(user.TelegramUsername)
                ? "tu Telegram"
                : $"@{user.TelegramUsername}";
            return new TelegramTestResponseDto(true, $"Mensaje de prueba enviado a {handle}.");
        }

        if (sendResult.Outcome == TelegramSendOutcome.BlockedOrNotFound)
        {
            await ClearTelegramLinkAsync(user, DateTimeOffset.UtcNow, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new TelegramTestResponseDto(
                false,
                "El bot fue bloqueado o el chat ya no existe. Volvé a vincular tu cuenta desde Perfil.");
        }

        logger.LogWarning("Falló el envío de prueba por Telegram para {UserId}: {Error}", userId, sendResult.ErrorMessage);
        return new TelegramTestResponseDto(
            false,
            "No pudimos comunicarnos con Telegram en este momento. Intentá de nuevo en unos segundos.");
    }

    public async Task ProcessUpdateAsync(TelegramUpdate update, CancellationToken cancellationToken = default)
    {
        var message = update.Message;
        if (message is null || message.Chat is null || string.IsNullOrWhiteSpace(message.Text))
        {
            return;
        }

        if (!string.Equals(message.Chat.Type, "private", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var chatId = message.Chat.Id;
        var username = message.From?.Username ?? message.Chat.Username;
        var text = message.Text.Trim();
        var parts = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var rawCommand = parts[0].Split('@')[0].ToLowerInvariant();
        var argument = parts.Length > 1 ? parts[1].Trim() : string.Empty;

        switch (rawCommand)
        {
            case "/start":
                await HandleStartAsync(chatId, username, argument, cancellationToken);
                break;
            case "/estado":
                await HandleStatusAsync(chatId, cancellationToken);
                break;
            case "/misplantas":
                await HandleMyPlantsAsync(chatId, cancellationToken);
                break;
            case "/desvincular":
                await HandleUnlinkCommandAsync(chatId, cancellationToken);
                break;
            case "/ayuda":
            case "/help":
                await SendHelpAsync(chatId, cancellationToken);
                break;
            default:
                await botClient.SendMessageAsync(
                    chatId,
                    "No reconocí ese comando. Escribí /ayuda para ver qué podés consultar en BotanIA.",
                    cancellationToken: cancellationToken);
                break;
        }
    }

    private async Task HandleStartAsync(
        long chatId,
        string? username,
        string linkCode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(linkCode))
        {
            var existing = await users.GetByTelegramChatIdAsync(chatId, cancellationToken);
            if (existing is not null && existing.DisabledAt is null)
            {
                await botClient.SendMessageAsync(
                    chatId,
                    $"🌿 Tu cuenta <b>{TelegramMessageFormatter.Encode(existing.DisplayName)}</b> ya está vinculada.\nEscribí /estado para ver tu jardín o /ayuda para ver los comandos.",
                    cancellationToken: cancellationToken);
            }
            else
            {
                await botClient.SendMessageAsync(
                    chatId,
                    """
                    🌱 <b>¡Hola! Soy BotanIA Alertas.</b>

                    Para vincular tu cuenta:
                    1. Entrá a <b>Perfil → Notificaciones</b> en BotanIA.
                    2. Tocá el botón <b>Vincular</b> en la tarjeta de Telegram.
                    3. Abrí el enlace directo o mandame <code>/start TU_CODIGO</code>.
                    """,
                    cancellationToken: cancellationToken);
            }

            return;
        }

        var normalizedCode = linkCode.Trim().ToUpperInvariant();
        var user = await users.GetByTelegramLinkCodeAsync(normalizedCode, cancellationToken);
        var now = DateTimeOffset.UtcNow;

        if (user is null
            || user.DisabledAt is not null
            || !user.TelegramLinkExpiresAt.HasValue
            || user.TelegramLinkExpiresAt.Value < now)
        {
            await botClient.SendMessageAsync(
                chatId,
                "❌ Ese código de vinculación no es válido o ya venció.\nGenerá uno nuevo desde <b>Perfil → Notificaciones</b> en BotanIA.",
                cancellationToken: cancellationToken);
            return;
        }

        if (!user.IsPremium())
        {
            await botClient.SendMessageAsync(
                chatId,
                "⭐ La vinculación con el bot de Telegram es exclusiva del <b>Plan Premium</b> de BotanIA.\nCuando actives tu plan, generá un código nuevo desde <b>Perfil → Notificaciones</b>.",
                cancellationToken: cancellationToken);
            return;
        }

        // Si este chat estaba conectado a otra cuenta anterior, limpiarla antes de reasignar el chatId único.
        var previousOwner = await users.GetByTelegramChatIdAsync(chatId, cancellationToken);
        if (previousOwner is not null && previousOwner.Id != user.Id)
        {
            await ClearTelegramLinkAsync(previousOwner, now, cancellationToken);
        }

        user.TelegramChatId = chatId;
        user.TelegramUsername = string.IsNullOrWhiteSpace(username) ? null : username.Trim();
        user.TelegramLinkedAt = now;
        user.TelegramLinkCode = null;
        user.TelegramLinkExpiresAt = null;
        user.UpdatedAt = now;

        await EnableTelegramPreferencesAsync(user.Id, now, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Usuario {UserId} vinculado con Telegram chat {ChatId}.", user.Id, chatId);

        var (welcomeHtml, button) = TelegramMessageFormatter.FormatWelcomeMessage(
            user.DisplayName,
            options.Value.FrontendBaseUrl);
        await botClient.SendMessageAsync(chatId, welcomeHtml, button, cancellationToken);
    }

    private async Task HandleStatusAsync(long chatId, CancellationToken cancellationToken)
    {
        var user = await GetActiveLinkedPremiumUserOrReplyAsync(chatId, cancellationToken);
        if (user is null)
        {
            return;
        }

        var plantList = plants is not null
            ? await plants.GetSummariesByUserIdAsync(user.Id, cancellationToken)
            : [];
        var activeNotifications = notifications is not null
            ? await notifications.ListByUserIdAsync(user.Id, cancellationToken)
            : [];
        var urgentCount = activeNotifications.Count(n => n.Priority == "urgent");

        var sb = new StringBuilder();
        sb.AppendLine($"🌿 <b>Estado de tu jardín — {TelegramMessageFormatter.Encode(user.DisplayName)}</b>");
        sb.AppendLine();
        sb.AppendLine($"• <b>Plantas activas:</b> {plantList.Count}");
        sb.AppendLine($"• <b>Alertas sin resolver:</b> {activeNotifications.Count}" +
                      (urgentCount > 0 ? $" ({urgentCount} urgentes 🚨)" : string.Empty));

        if (locations is not null && weather is not null)
        {
            try
            {
                var userLocations = await locations.ListByOwnerAsync(user.Id, cancellationToken);
                var defaultLocation = userLocations.FirstOrDefault(l => l.IsDefault) ?? userLocations.FirstOrDefault();
                if (defaultLocation is not null)
                {
                    var currentWeather = await weather.GetByLocationIdAsync(defaultLocation.Id, cancellationToken);
                    if (currentWeather?.Current is not null)
                    {
                        var temp = Math.Round(currentWeather.Current.TemperatureCelsius, 1);
                        sb.AppendLine(
                            $"• <b>Clima ({TelegramMessageFormatter.Encode(defaultLocation.Name)}):</b> {temp} °C, {TelegramMessageFormatter.Encode(currentWeather.Current.Description)}");
                    }
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo consultar el clima para /estado del usuario {UserId}", user.Id);
            }
        }

        if (activeNotifications.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("<b>Últimas alertas activas:</b>");
            foreach (var item in activeNotifications.Take(5))
            {
                var mark = item.Priority == "urgent" ? "🚨" : "•";
                sb.AppendLine($"{mark} {TelegramMessageFormatter.Encode(item.Title)}");
            }
        }

        var button = TelegramMessageFormatter.TryBuildPublicButton(
            "Abrir inicio en BotanIA",
            "/inicio",
            options.Value.FrontendBaseUrl);
        await botClient.SendMessageAsync(chatId, sb.ToString().TrimEnd(), button, cancellationToken);
    }

    private async Task HandleMyPlantsAsync(long chatId, CancellationToken cancellationToken)
    {
        var user = await GetActiveLinkedPremiumUserOrReplyAsync(chatId, cancellationToken);
        if (user is null)
        {
            return;
        }

        var plantList = plants is not null
            ? await plants.GetSummariesByUserIdAsync(user.Id, cancellationToken)
            : [];

        if (plantList.Count == 0)
        {
            var addButton = TelegramMessageFormatter.TryBuildPublicButton(
                "Registrar mi primera planta",
                "/plantas/nueva",
                options.Value.FrontendBaseUrl);
            await botClient.SendMessageAsync(
                chatId,
                "🌱 Todavía no tenés plantas activas registradas en BotanIA.",
                addButton,
                cancellationToken);
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"🪴 <b>Tus plantas activas ({plantList.Count})</b>");
        sb.AppendLine();

        foreach (var plant in plantList.Take(10))
        {
            var stage = plant.LifecycleStage switch
            {
                "seed" => "Semilla",
                "seedling" => "Plantín",
                _ => "Planta"
            };
            var species = string.IsNullOrWhiteSpace(plant.SpeciesCommonName)
                ? string.Empty
                : $" · {TelegramMessageFormatter.Encode(plant.SpeciesCommonName)}";
            var loc = string.IsNullOrWhiteSpace(plant.LocationName)
                ? string.Empty
                : $" ({TelegramMessageFormatter.Encode(plant.LocationName)})";

            sb.AppendLine($"• <b>{TelegramMessageFormatter.Encode(plant.Name)}</b> — {stage}{species}{loc}");
        }

        if (plantList.Count > 10)
        {
            sb.AppendLine();
            sb.AppendLine($"<i>Mostrando 10 de {plantList.Count} plantas. Mirá el catálogo completo en la web.</i>");
        }

        var catalogButton = TelegramMessageFormatter.TryBuildPublicButton(
            "Ver catálogo en BotanIA",
            "/plantas",
            options.Value.FrontendBaseUrl);
        await botClient.SendMessageAsync(chatId, sb.ToString().TrimEnd(), catalogButton, cancellationToken);
    }

    private async Task HandleUnlinkCommandAsync(long chatId, CancellationToken cancellationToken)
    {
        var user = await users.GetByTelegramChatIdAsync(chatId, cancellationToken);
        if (user is null)
        {
            await botClient.SendMessageAsync(
                chatId,
                "Este chat no estaba vinculado a ninguna cuenta de BotanIA.",
                cancellationToken: cancellationToken);
            return;
        }

        await ClearTelegramLinkAsync(user, DateTimeOffset.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await botClient.SendMessageAsync(
            chatId,
            "🔌 Listo, desvinculamos tu cuenta de BotanIA de este chat. Cuando quieras podés volver a conectarla desde Perfil → Notificaciones.",
            cancellationToken: cancellationToken);
    }

    private Task SendHelpAsync(long chatId, CancellationToken cancellationToken) =>
        botClient.SendMessageAsync(
            chatId,
            """
            🤖 <b>Comandos de BotanIA Alertas</b>

            /estado — Resumen de plantas, alertas activas y clima
            /misplantas — Lista de tus plantas registradas
            /desvincular — Desconectar tu cuenta de este chat
            /ayuda — Mostrar esta ayuda

            <i>Las acciones de cuidado, riego y configuración de sensores se realizan desde la app web de BotanIA.</i>
            """,
            cancellationToken: cancellationToken);

    private async Task<AppUser?> GetActiveLinkedPremiumUserOrReplyAsync(long chatId, CancellationToken cancellationToken)
    {
        var user = await users.GetByTelegramChatIdAsync(chatId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            await botClient.SendMessageAsync(
                chatId,
                "Todavía no vinculaste este chat con tu cuenta de BotanIA.\nEntrá a <b>Perfil → Notificaciones → Bot de Telegram</b> y tocá <b>Vincular</b>.",
                cancellationToken: cancellationToken);
            return null;
        }

        if (!user.IsPremium())
        {
            await botClient.SendMessageAsync(
                chatId,
                "⭐ Los comandos y alertas de Telegram son exclusivos del <b>Plan Premium</b> de BotanIA.\nTu chat sigue guardado por si renovás tu plan. Si querés desconectarlo, escribí /desvincular.",
                cancellationToken: cancellationToken);
            return null;
        }

        return user;
    }

    private async Task EnableTelegramPreferencesAsync(
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var prefs = await preferencesRepository.GetByUserIdAsync(userId, cancellationToken);
        if (prefs is null)
        {
            prefs = NotificationPreferencesService.CreateDefaultEntity(userId, now);
            await preferencesRepository.AddAsync(prefs, cancellationToken);
        }
        else
        {
            NotificationPreferencesService.EnsureAllCategoryRows(prefs, now);
        }

        prefs.TelegramEnabled = true;
        prefs.UpdatedAt = now;

        // Si el usuario nunca había habilitado categorías para Telegram, activar alertas clave por defecto.
        if (!prefs.Categories.Any(c => c.TelegramEnabled))
        {
            foreach (var row in prefs.Categories.Where(c => DefaultTelegramCategories.Contains(c.Category)))
            {
                row.TelegramEnabled = true;
                row.UpdatedAt = now;
            }
        }
    }

    private async Task ClearTelegramLinkAsync(
        AppUser user,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        user.TelegramChatId = null;
        user.TelegramUsername = null;
        user.TelegramLinkedAt = null;
        user.TelegramLinkCode = null;
        user.TelegramLinkExpiresAt = null;
        user.UpdatedAt = now;

        var prefs = await preferencesRepository.GetByUserIdAsync(user.Id, cancellationToken);
        if (prefs is not null && prefs.TelegramEnabled)
        {
            prefs.TelegramEnabled = false;
            prefs.UpdatedAt = now;
        }
    }

    private static string GenerateLinkCode()
    {
        Span<char> buffer = stackalloc char[8];
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        }

        return new string(buffer);
    }
}
