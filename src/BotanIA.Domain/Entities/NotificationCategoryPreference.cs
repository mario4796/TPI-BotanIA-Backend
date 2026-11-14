namespace BotanIA.Domain.Entities;

/// <summary>Preferencia por canal (Push, Email, Telegram) para una categoría específica de alerta.</summary>
public class NotificationCategoryPreference
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Category { get; set; } = null!;
    public bool PushEnabled { get; set; } = true;
    public bool EmailEnabled { get; set; }
    public bool TelegramEnabled { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
