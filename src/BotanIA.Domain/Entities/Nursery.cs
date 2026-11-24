namespace BotanIA.Domain.Entities;

public class Nursery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = null!;
    public string AddressLine { get; set; } = null!;
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string HoursLabel { get; set; } = null!;
    public string Categories { get; set; } = null!;
    public string? GooglePlaceId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ArchivedAt { get; set; }
    public List<NurseryReview> Reviews { get; set; } = [];
}