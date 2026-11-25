namespace BotanIA.Application.Plans;

public sealed class PremiumFeatureRequiredException : Exception
{
    public PremiumFeatureRequiredException(string featureCode, string message)
        : base(message)
    {
        FeatureCode = featureCode;
    }

    public string ErrorCode => PlanErrorCodes.PremiumRequired;
    public string FeatureCode { get; }
    public string RequiredPlan => "premium";
}

public sealed class PlanLimitExceededException : Exception
{
    public PlanLimitExceededException(
        string limitCode,
        string featureCode,
        string message,
        int used,
        int limit,
        DateTimeOffset? resetsAt = null)
        : base(message)
    {
        LimitCode = limitCode;
        FeatureCode = featureCode;
        Used = used;
        Limit = limit;
        ResetsAt = resetsAt;
    }

    public string LimitCode { get; }
    public string FeatureCode { get; }
    public int Used { get; }
    public int Limit { get; }
    public DateTimeOffset? ResetsAt { get; }
}
