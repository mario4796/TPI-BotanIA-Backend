namespace BotanIA.Domain.Entities;

public class TravelMode
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid UserId { get; set; }

    public Guid LocationId { get; set; }

    public string Token { get; set; } = null!;

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset EndsAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}
