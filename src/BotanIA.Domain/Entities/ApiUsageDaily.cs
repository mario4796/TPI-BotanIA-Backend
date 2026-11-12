namespace BotanIA.Domain.Entities;

public class ApiUsageDaily
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ApiName { get; set; } = null!; 
    public DateOnly Date { get; set; }
    public int RequestCount { get; set; }
}