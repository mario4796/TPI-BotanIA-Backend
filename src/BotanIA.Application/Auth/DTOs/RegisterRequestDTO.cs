using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Auth.DTOs
{
    public class RegisterRequestDto
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? TimeZone { get; set; }
        public string LocationName { get; set; } = "Casa";
        public string ProvinceId { get; set; } = string.Empty;
        public string LocalityId { get; set; } = string.Empty;
    }
}
