using System;

namespace BotanIA.Application.Auth.DTOs
{
    public class AppUserDto
    {
        public Guid Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public DateOnly? BirthDate { get; set; }
        public string? AvatarUrl { get; set; }
        public string TemperatureUnit { get; set; } = "celsius";
        public string PlanTier { get; set; } = "freemium";
        public string Role { get; set; } = "user";
        public string TimeZone { get; set; } = "America/Argentina/Buenos_Aires";
    }
}
