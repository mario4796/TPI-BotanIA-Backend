namespace BotanIA.Application.Plants.DTOs;

public class CompatibilityDetailDto
{
    public string RelationshipType { get; set; } = null!;
    public string CompanionPlantName { get; set; } = null!;
    public string Reason { get; set; } = null!;
}