namespace BotanIA.Application.Auth;

public sealed class AccountSuspendedException : Exception
{
    public AccountSuspendedException()
        : base("La cuenta está suspendida.")
    {
    }
}
