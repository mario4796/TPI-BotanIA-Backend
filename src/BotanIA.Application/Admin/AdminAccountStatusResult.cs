namespace BotanIA.Application.Admin;

public enum AdminAccountStatusResult
{
    Updated,
    NotFound,
    CannotDisableSelf,
    CannotDisableLastAdmin,
    ConcurrentUpdate
}
