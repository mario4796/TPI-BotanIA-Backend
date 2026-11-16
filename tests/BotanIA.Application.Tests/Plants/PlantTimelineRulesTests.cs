using BotanIA.Application.Plants;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantTimelineRulesTests
{
    [Fact]
    public void PrimeraLecturaSaludableNoCreaHito()
    {
        Assert.Null(PlantTimelineRules.Evaluate(null, 55, 40, 22));
    }

    [Fact]
    public void SustratoSecoAbreUnEstadoCritico()
    {
        var transition = PlantTimelineRules.Evaluate("healthy", 12, 40, 22);

        Assert.NotNull(transition);
        Assert.Equal("critical", transition.HealthStatus);
        Assert.Equal("Sustrato seco", transition.ConditionLabel);
        Assert.Equal("urgent", transition.Priority);
    }

    [Fact]
    public void ElMismoEstadoNoRepiteElHito()
    {
        Assert.Null(PlantTimelineRules.Evaluate("critical", 10, 40, 22));
    }

    [Fact]
    public void LaRecuperacionEsperaAQueLaHumedadSeSostenga()
    {
        Assert.Null(PlantTimelineRules.Evaluate("critical", 22, 40, 22));

        var recovered = PlantTimelineRules.Evaluate("critical", 48, 40, 22);

        Assert.NotNull(recovered);
        Assert.Equal("healthy", recovered.HealthStatus);
    }

    [Theory]
    [InlineData("critical", "critical")]
    [InlineData("worsening", "critical")]
    [InlineData("mild_stress", "attention")]
    [InlineData("recovering", "attention")]
    [InlineData("healthy", "healthy")]
    [InlineData("stable", "healthy")]
    public void LaBandaVisualAgrupaLosEstadosGuardados(string status, string band)
    {
        Assert.Equal(band, PlantTimelineRules.Band(status));
    }
}
