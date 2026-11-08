using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants;

public static class WateringFrequencyCalculator
{
    private const int DefaultIntervalHours = 48;
    private const int MinimumIntervalHours = 6;
    private const int MaximumIntervalHours = 720;

    public static WateringFrequencyResult Calculate(Species? species, Plant plant)
    {
        return Calculate(
            species?.BaseWateringIntervalHours,
            species?.Category,
            plant.LifecycleStage,
            plant.Environment,
            plant.PotType);
    }

    public static WateringFrequencyResult Calculate(
        int? baseIntervalHours,
        string? category,
        string? lifecycleStage,
        string? environment,
        string? potType)
    {
        var intervalHours = baseIntervalHours ?? GetCategoryFallback(category);
        var source = baseIntervalHours is not null ? "catalog" : "fallback";

        intervalHours += GetLifecycleAdjustment(lifecycleStage);
        intervalHours += GetEnvironmentAdjustment(environment);
        intervalHours += GetCultivationAdjustment(potType);

        return new WateringFrequencyResult(
            Math.Clamp(intervalHours, MinimumIntervalHours, MaximumIntervalHours),
            source);
    }

    private static int GetCategoryFallback(string? category) =>
        category?.Trim().ToLowerInvariant() switch
        {
            "aromatic" => 36,
            "vegetable" => 48,
            "fruit" => 72,
            "flower" => 72,
            "indoor" => 120,
            "succulent" => 240,
            _ => DefaultIntervalHours
        };

    private static int GetLifecycleAdjustment(string? lifecycleStage) =>
        lifecycleStage?.Trim().ToLowerInvariant() switch
        {
            "seed" => -24,
            "seedling" => -24,
            "juvenile" => -6,
            _ => 0
        };

    private static int GetEnvironmentAdjustment(string? environment) =>
        environment?.Trim().ToLowerInvariant() switch
        {
            "outdoor" => -6,
            "covered" => 6,
            "indoor" => 12,
            _ => 0
        };

    private static int GetCultivationAdjustment(string? potType)
    {
        var normalized = potType?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Contains("almácigo", StringComparison.Ordinal)
            || normalized.Contains("almacigo", StringComparison.Ordinal))
        {
            return -12;
        }

        if (normalized.Contains("maceta", StringComparison.Ordinal))
        {
            return -6;
        }

        if (normalized.Contains("jardinera", StringComparison.Ordinal))
        {
            return 0;
        }

        if (normalized.Contains("tierra", StringComparison.Ordinal))
        {
            return 12;
        }

        return 0;
    }
}

public sealed record WateringFrequencyResult(int IntervalHours, string Source);
