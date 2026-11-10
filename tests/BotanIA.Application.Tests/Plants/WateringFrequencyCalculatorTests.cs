using BotanIA.Application.Plants;

namespace BotanIA.Application.Tests.Plants;

public sealed class WateringFrequencyCalculatorTests
{
    [Fact]
    public void UsaLaFrecuenciaDelCatalogoYAplicaElContextoDeLaPlanta()
    {
        var result = WateringFrequencyCalculator.Calculate(
            baseIntervalHours: 48,
            category: "vegetable",
            lifecycleStage: "mature",
            environment: "outdoor",
            potType: "Maceta");

        Assert.Equal(36, result.IntervalHours);
        Assert.Equal("catalog", result.Source);
    }

    [Fact]
    public void AjustaUnaPlantaSeedlingYAlmacigoSinBajarDelMinimo()
    {
        var result = WateringFrequencyCalculator.Calculate(
            baseIntervalHours: 48,
            category: "vegetable",
            lifecycleStage: "seedling",
            environment: "outdoor",
            potType: "Almácigo");

        Assert.Equal(6, result.IntervalHours);
        Assert.Equal("catalog", result.Source);
    }

    [Fact]
    public void UsaFallbackPorCategoriaCuandoLaEspecieNoTieneFrecuencia()
    {
        var result = WateringFrequencyCalculator.Calculate(
            baseIntervalHours: null,
            category: "succulent",
            lifecycleStage: "mature",
            environment: "indoor",
            potType: "Maceta");

        Assert.Equal(246, result.IntervalHours);
        Assert.Equal("fallback", result.Source);
    }

    [Fact]
    public void UsaFallbackGeneralCuandoNoHayEspecieNiCategoria()
    {
        var result = WateringFrequencyCalculator.Calculate(
            baseIntervalHours: null,
            category: null,
            lifecycleStage: "mature",
            environment: "outdoor",
            potType: null);

        Assert.Equal(42, result.IntervalHours);
        Assert.Equal("fallback", result.Source);
    }

    [Fact]
    public void LimitaValoresExtremosAlRangoPermitido()
    {
        var tooShort = WateringFrequencyCalculator.Calculate(
            baseIntervalHours: 1,
            category: null,
            lifecycleStage: "seedling",
            environment: "outdoor",
            potType: "Almácigo");
        var tooLong = WateringFrequencyCalculator.Calculate(
            baseIntervalHours: 1000,
            category: null,
            lifecycleStage: "mature",
            environment: null,
            potType: null);

        Assert.Equal(6, tooShort.IntervalHours);
        Assert.Equal(720, tooLong.IntervalHours);
    }
}
