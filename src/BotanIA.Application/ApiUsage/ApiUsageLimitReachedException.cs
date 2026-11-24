namespace BotanIA.Application.ApiUsage;

public sealed class ApiUsageLimitReachedException : Exception
{
    public ApiUsageLimitReachedException(string apiName, int limit)
        : base($"Se alcanzó el límite diario de {limit} consultas a {apiName}.")
    {
        ApiName = apiName;
        Limit = limit;
    }

    public string ApiName { get; }
    public int Limit { get; }
}
