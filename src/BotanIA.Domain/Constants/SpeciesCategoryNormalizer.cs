using System.Globalization;
using System.Text;

namespace BotanIA.Domain.Constants;

/// <summary>Normaliza categorías de especies (seed en inglés o textos en español de alta manual/IA) a las 6 categorías canónicas de BotanIA.</summary>
public static class SpeciesCategoryNormalizer
{
    public const string Vegetable = "vegetable";
    public const string Aromatic = "aromatic";
    public const string Fruit = "fruit";
    public const string Flower = "flower";
    public const string Indoor = "indoor";
    public const string Succulent = "succulent";

    public static readonly IReadOnlyList<string> CanonicalCategories =
    [
        Vegetable,
        Aromatic,
        Fruit,
        Flower,
        Indoor,
        Succulent
    ];

    public static string? Normalize(string? rawCategory)
    {
        if (string.IsNullOrWhiteSpace(rawCategory))
        {
            return null;
        }

        var key = FoldToAsciiLower(rawCategory);
        if (key.Length == 0)
        {
            return null;
        }

        if (key is Vegetable or "vegetal" or "vegetales" or "huerta" or "hortaliza" or "hortalizas" or "verdura" or "verduras" or "leguminosa" or "tuberculo")
        {
            return Vegetable;
        }

        if (key is Aromatic or "aromatica" or "aromaticas" or "hierba" or "hierbas" or "condimento" or "especia")
        {
            return Aromatic;
        }

        if (key is Fruit or "fruta" or "frutal" or "frutales" or "citrico" or "citricos" or "arbol frutal")
        {
            return Fruit;
        }

        if (key is Flower or "flor" or "flores" or "ornamental" or "ornamentales" or "arbusto ornamental" or "floracion")
        {
            return Flower;
        }

        if (key is Indoor or "interior" or "interiores" or "tropical" or "follaje" or "planta de interior")
        {
            return Indoor;
        }

        if (key is Succulent or "suculenta" or "suculentas" or "cactus" or "cactacea" or "cactaceas" or "crasa" or "crasas")
        {
            return Succulent;
        }

        if (key.Contains("suculent", StringComparison.Ordinal) || key.Contains("cactus", StringComparison.Ordinal) || key.Contains("cactac", StringComparison.Ordinal))
        {
            return Succulent;
        }

        if (key.Contains("aromat", StringComparison.Ordinal) || key.Contains("hierba", StringComparison.Ordinal))
        {
            return Aromatic;
        }

        if (key.Contains("hortaliz", StringComparison.Ordinal) || key.Contains("huerta", StringComparison.Ordinal) || key.Contains("vegetal", StringComparison.Ordinal))
        {
            return Vegetable;
        }

        if (key.Contains("frutal", StringComparison.Ordinal) || key.Contains("citric", StringComparison.Ordinal))
        {
            return Fruit;
        }

        if (key.Contains("interior", StringComparison.Ordinal) || key.Contains("tropical", StringComparison.Ordinal))
        {
            return Indoor;
        }

        if (key.Contains("flor", StringComparison.Ordinal) || key.Contains("ornamental", StringComparison.Ordinal))
        {
            return Flower;
        }

        return null;
    }

    internal static string FoldToAsciiLower(string value)
    {
        var decomposed = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastWasSpace = false;

        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace && builder.Length > 0)
                {
                    builder.Append(' ');
                    lastWasSpace = true;
                }
                continue;
            }

            builder.Append(ch);
            lastWasSpace = false;
        }

        return builder.ToString().Trim();
    }
}
