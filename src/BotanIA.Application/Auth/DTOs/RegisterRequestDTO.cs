using System;

namespace BotanIA.Application.Auth.DTOs
{
    public class RegisterRequestDto
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public DateOnly? BirthDate { get; set; }
        public string? TimeZone { get; set; }
        public string LocationName { get; set; } = "Casa";
        public string ProvinceId { get; set; } = string.Empty;
        public string LocalityId { get; set; } = string.Empty;
    }
}
