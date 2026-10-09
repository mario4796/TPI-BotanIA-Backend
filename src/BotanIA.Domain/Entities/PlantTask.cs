namespace BotanIA.Domain.Entities;

public class PlantTask //La tarea pendiente o cumplida: “regar el viernes”
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public Guid? CompletedByCareEventId { get; set; }
    public string ActionType { get; set; } = null!;
    public string Title { get; set; } = null!;
    public string? Instructions { get; set; }
    public string Source { get; set; } = "user";
    public string Status { get; set; } = "pending";
    public DateTimeOffset? DueAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}