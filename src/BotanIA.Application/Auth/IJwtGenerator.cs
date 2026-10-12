using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Auth
{
    public interface IJwtGenerator
    {
        string GenerateToken(Guid userId, string email, string planTier);
    }
}
