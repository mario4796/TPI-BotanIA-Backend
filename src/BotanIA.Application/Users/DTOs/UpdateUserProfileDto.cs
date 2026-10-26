namespace BotanIA.Application.Users.DTOs;

public sealed class UpdateUserProfileDto
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? DisplayName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? TemperatureUnit { get; set; }
    public Guid? LocationId { get; set; }
    public string? LocationName { get; set; }
}
