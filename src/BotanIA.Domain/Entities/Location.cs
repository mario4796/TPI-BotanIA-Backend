namespace BotanIA.Domain.Entities;

public class Location
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public string Name { get; set; } = null!;
    public string ProvinceGeorefId { get; set; } = null!;
    public string Province { get; set; } = null!;
    public string LocalityGeorefId { get; set; } = null!;
    public string City { get; set; } = null!;
    public string CountryCode { get; set; } = "AR";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string TimeZone { get; set; } = "America/Argentina/Buenos_Aires";
    public bool IsDefault { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ArchivedAt { get; set; }
}
