namespace BotanIA.Domain.Entities;

public class NurseryReview
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid NurseryId { get; set; }
    public string AuthorName { get; set; } = null!;
    public int Rating { get; set; }
    public string Comment { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}