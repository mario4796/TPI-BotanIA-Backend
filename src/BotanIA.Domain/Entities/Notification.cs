namespace BotanIA.Domain.Entities;


public class Notification
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = null!;
    public string Body { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public Guid? TargetId { get; set; }
    public string Icon { get; set; } = null!;
    public string? ActionLabel { get; set; }
    public string SourceType { get; set; } = null!;
    public Guid SourceId { get; set; }
    public string Priority { get; set; } = "normal";
    public bool SentViaPush { get; set; }
    public bool SentViaTelegram { get; set; }
    public DateTimeOffset? TelegramSentAt { get; set; }
    public int TelegramAttempts { get; set; }
    public string? TelegramLastError { get; set; }
    public bool SentViaEmail { get; set; }
    public DateTimeOffset? EmailSentAt { get; set; }
    public int EmailAttempts { get; set; }
    public string? EmailLastError { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ExpectedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
}