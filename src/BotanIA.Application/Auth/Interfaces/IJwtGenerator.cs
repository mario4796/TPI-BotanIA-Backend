using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Auth.Interfaces
{
    public interface IJwtGenerator
    {
        string GenerateToken(Guid userId, string email, string planTier, string role = "user");
    }
}
