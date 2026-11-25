namespace BotanIA.Application.Plans;

public sealed class PlanLimitsOptions
{
    public const string SectionName = "PlanLimits";

    public int FreeMaxLocations { get; set; } = 1;
    public int FreeMonthlyHealthScansPerPlant { get; set; } = 4;
    public int FreeMonthlyHealthScansTotal { get; set; } = 20;
    public decimal PremiumStoreDiscountPercent { get; set; } = 10m;
}
