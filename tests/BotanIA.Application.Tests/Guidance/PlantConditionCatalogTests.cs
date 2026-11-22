using System.Text.RegularExpressions;
using BotanIA.Domain.Constants;

namespace BotanIA.Application.Tests.Guidance;

public sealed class PlantConditionCatalogTests
{
    [Fact]
    public void queElCatalogoTengaExactamenteVeinteAfeccionesNormalizadasYConsistentes()
    {
        Assert.Equal(20, PlantConditionCatalog.All.Count);
        Assert.Equal(15, PlantConditionCatalog.OutbreakEligible.Count);
        Assert.Equal(5, PlantConditionCatalog.All.Count(c => !c.IsOutbreakEligible));

        var distinctCodes = PlantConditionCatalog.All
            .Select(c => c.Code)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(20, distinctCodes.Length);

        foreach (var condition in PlantConditionCatalog.All)
        {
            Assert.Matches(new Regex("^[a-z]+(?:_[a-z]+)*$"), condition.Code);
            Assert.False(string.IsNullOrWhiteSpace(condition.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(condition.VisualHint));
            Assert.NotEmpty(condition.PreventiveTips);

            if (condition.IsOutbreakEligible)
            {
                Assert.True(condition.Kind is PlantConditionCatalog.KindFungal or PlantConditionCatalog.KindPest);
                Assert.NotEmpty(condition.AffectedCategories);
                Assert.NotEmpty(condition.EnvironmentScope);
                Assert.All(condition.AffectedCategories, cat => Assert.Contains(cat, SpeciesCategoryNormalizer.CanonicalCategories));
            }
            else
            {
                Assert.Equal(PlantConditionCatalog.KindAbiotic, condition.Kind);
                Assert.Empty(condition.AffectedCategories);
            }

            var entity = condition.ToEntity();
            Assert.Equal(condition.Code, entity.Code);
            Assert.Equal(condition.DisplayName, entity.DisplayName);
            Assert.Equal(condition.IsOutbreakEligible, entity.IsOutbreakEligible);
        }
    }

    [Theory]
    [InlineData("powdery_mildew", "powdery_mildew")]
    [InlineData("POWDERY-MILDEW", "powdery_mildew")]
    [InlineData("Oídio", "powdery_mildew")]
    [InlineData("  oidio  ", "powdery_mildew")]
    [InlineData("Arañuela roja", "spider_mites")]
    [InlineData("mosquita blanca", "whiteflies")]
    [InlineData("cochinilla algodonosa", "mealybugs")]
    [InlineData("Pulgones", "aphids")]
    [InlineData("tizón foliar", "blight")]
    [InlineData("Exceso de riego", "overwatering_root_rot")]
    [InlineData("none", null)]
    [InlineData("uncertain", null)]
    [InlineData("Saludable", null)]
    [InlineData("algo inventado por ia", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void queNormaliceCodigosYSinonimosDeAfeccionesSinRomperValoresDesconocidos(string? raw, string? expected)
    {
        Assert.Equal(expected, PlantConditionCatalog.NormalizeCode(raw));
    }

    [Theory]
    [InlineData("vegetable", "vegetable")]
    [InlineData("Vegetales", "vegetable")]
    [InlineData("Huerta", "vegetable")]
    [InlineData("Aromáticas", "aromatic")]
    [InlineData("fruit", "fruit")]
    [InlineData("Cítricos", "fruit")]
    [InlineData("Flores", "flower")]
    [InlineData("Ornamental", "flower")]
    [InlineData("Interior", "indoor")]
    [InlineData("Suculentas", "succulent")]
    [InlineData("Cactus", "succulent")]
    [InlineData("Otras", null)]
    [InlineData(null, null)]
    public void queNormaliceCategoriasDeEspeciesEnInglesYEspanol(string? raw, string? expected)
    {
        Assert.Equal(expected, SpeciesCategoryNormalizer.Normalize(raw));
    }

    [Fact]
    public void queOidioAfecteTomateYAlbahacaPeroNoCactusDeInterior()
    {
        Assert.True(PlantConditionCatalog.TryGet("powdery_mildew", out var powderyMildew));

        Assert.True(PlantConditionCatalog.AffectsPlant(powderyMildew, "vegetable", "outdoor"));
        Assert.True(PlantConditionCatalog.AffectsPlant(powderyMildew, "Aromáticas", "covered"));
        Assert.False(PlantConditionCatalog.AffectsPlant(powderyMildew, "succulent", "indoor"));
        Assert.False(PlantConditionCatalog.AffectsPlant(powderyMildew, "Suculentas", "outdoor"));
    }

    [Fact]
    public void queMildiuSoloAfecteAmbientesExpuestosYNoInterior()
    {
        Assert.True(PlantConditionCatalog.TryGet("downy_mildew", out var downyMildew));

        Assert.True(PlantConditionCatalog.AffectsPlant(downyMildew, "vegetable", "outdoor"));
        Assert.True(PlantConditionCatalog.AffectsPlant(downyMildew, "Vegetales", "covered"));
        Assert.False(PlantConditionCatalog.AffectsPlant(downyMildew, "vegetable", "indoor"));
    }

    [Fact]
    public void queCochinillaAfecteTambienSuculentasYEspeciesSinCategoria()
    {
        Assert.True(PlantConditionCatalog.TryGet("mealybugs", out var mealybugs));

        Assert.True(PlantConditionCatalog.AffectsPlant(mealybugs, "succulent", "indoor"));
        Assert.True(PlantConditionCatalog.AffectsPlant(mealybugs, "Cactus", "outdoor"));
        Assert.True(PlantConditionCatalog.AffectsPlant(mealybugs, null, "indoor"));
    }

    [Fact]
    public void queAfeccionesAbioticasNuncaDisparenElegibilidadDeFoco()
    {
        Assert.True(PlantConditionCatalog.TryGet("overwatering_root_rot", out var rootRot));

        Assert.False(PlantConditionCatalog.AffectsPlant(rootRot, "vegetable", "outdoor", exactSpeciesMatch: true));
        Assert.False(PlantConditionCatalog.AffectsPlant(rootRot, "indoor", "indoor"));
    }

    [Fact]
    public void queCoincidenciaExactaDeEspecieIncluyaLaPlantaAunqueFalteCategoria()
    {
        Assert.True(PlantConditionCatalog.TryGet("blight", out var blight));

        Assert.True(PlantConditionCatalog.AffectsPlant(blight, null, "indoor", exactSpeciesMatch: true));
        Assert.False(PlantConditionCatalog.AffectsPlant(blight, null, "outdoor", exactSpeciesMatch: false));
    }

    [Fact]
    public void queLaReferenciaDePromptIncluyaLosVeinteCodigos()
    {
        var reference = PlantConditionCatalog.BuildPromptReference();

        foreach (var condition in PlantConditionCatalog.All)
        {
            Assert.Contains(condition.Code, reference, StringComparison.Ordinal);
        }
    }
}
