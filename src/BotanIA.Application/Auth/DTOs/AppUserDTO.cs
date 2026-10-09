using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Auth.DTOs
{
    public class AppUserDto
    {
        public Guid Id { get; set; } // UUID en BD
        public string Email { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string PlanTier { get; set; } = "freemium";
        public string TimeZone { get; set; } = "America/Argentina/Buenos_Aires";
    }
}
