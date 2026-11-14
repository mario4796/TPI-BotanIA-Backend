using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Telegram;

/// <summary>Worker de Long Polling para recibir comandos en entorno local sin necesidad de webhook HTTPS.</summary>
public sealed class TelegramPollingWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<TelegramOptions> options,
    ILogger<TelegramPollingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.IsConfigured || !settings.UsePolling)
        {
            return;
        }

        logger.LogInformation(
            "TelegramPollingWorker iniciado para @{BotUsername} (modo polling local).",
            settings.NormalizedBotUsername);

        using (var initScope = scopeFactory.CreateScope())
        {
            var initClient = initScope.ServiceProvider.GetRequiredService<ITelegramBotClient>();
            await initClient.DeleteWebhookAsync(stoppingToken);
            await initClient.SetMyCommandsAsync(stoppingToken);
        }

        long? offset = null;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var client = scope.ServiceProvider.GetRequiredService<ITelegramBotClient>();
                var telegramService = scope.ServiceProvider.GetRequiredService<ITelegramService>();

                var updates = await client.GetUpdatesAsync(offset, settings.PollingTimeoutSeconds, stoppingToken);
                if (updates.Count > 0)
                {
                    logger.LogInformation("TelegramPollingWorker recibió {Count} actualización(es).", updates.Count);
                }
                foreach (var update in updates)
                {
                    offset = update.UpdateId + 1;
                    try
                    {
                        await telegramService.ProcessUpdateAsync(update, stoppingToken);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        logger.LogError(ex, "Error procesando update Telegram {UpdateId}.", update.UpdateId);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Error en ciclo de polling de Telegram. Reintentando en 5s.");
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }
}
