using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Auth.DTOs
{
    public class AuthResponseDto
    {
        public string Token { get; set; } = string.Empty;
        public AppUserDto User { get; set; } = null!;
    }
}
