namespace BotanIA.Domain.Entities;

/// <summary>Preferencias generales de canales de notificación y horario tranquilo por usuario.</summary>
public class NotificationPreferences
{
    public Guid UserId { get; set; }
    public bool TelegramEnabled { get; set; }
    public bool EmailEnabled { get; set; } = true;
    public bool QuietHoursEnabled { get; set; } = true;
    public TimeOnly QuietFrom { get; set; } = new(22, 0);
    public TimeOnly QuietTo { get; set; } = new(8, 0);
    public bool UrgentOverride { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public List<NotificationCategoryPreference> Categories { get; set; } = [];
}
