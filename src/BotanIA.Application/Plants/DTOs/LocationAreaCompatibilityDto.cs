namespace BotanIA.Application.Plants.DTOs;

public class LocationAreaCompatibilityDto
{
    public Guid LocationId { get; set; }
    public string LocationName { get; set; } = null!;
    public List<CompatibilityDetailDto> Details { get; set; } = new();
}