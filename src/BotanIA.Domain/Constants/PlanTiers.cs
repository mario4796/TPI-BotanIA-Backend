namespace BotanIA.Domain.Constants;

public static class PlanTiers
{
    public const string Freemium = "freemium";
    public const string Premium = "premium";

    public static bool IsPremium(string? planTier) =>
        string.Equals(planTier?.Trim(), Premium, StringComparison.OrdinalIgnoreCase);

    public static string Normalize(string? planTier) =>
        IsPremium(planTier) ? Premium : Freemium;
}
