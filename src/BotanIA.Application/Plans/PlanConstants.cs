namespace BotanIA.Application.Plans;

public static class PlanFeatures
{
    public const string MultipleLocations = "multiple_locations";
    public const string HealthScans = "health_scans";
    public const string Telegram = "telegram";
    public const string PlantCompatibility = "plant_compatibility";
    public const string StoreDiscount = "store_discount";
}

public static class PlanErrorCodes
{
    public const string PremiumRequired = "PREMIUM_REQUIRED";
    public const string LocationLimitReached = "LOCATION_LIMIT_REACHED";
    public const string HealthScanPlantLimitReached = "HEALTH_SCAN_PLANT_LIMIT_REACHED";
    public const string HealthScanMonthlyLimitReached = "HEALTH_SCAN_MONTHLY_LIMIT_REACHED";
}
