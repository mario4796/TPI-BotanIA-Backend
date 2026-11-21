using BotanIA.Domain.Entities;

namespace BotanIA.Domain.Constants;

public sealed record PlantConditionDefinition(
    string Code,
    string DisplayName,
    string Kind,
    bool IsOutbreakEligible,
    string VisualHint,
    IReadOnlyList<string> AffectedCategories,
    IReadOnlyList<string> EnvironmentScope,
    IReadOnlyList<string> PreventiveTips)
{
    public PlantCondition ToEntity(DateTimeOffset? timestamp = null)
    {
        var now = timestamp ?? DateTimeOffset.UtcNow;
        return new PlantCondition
        {
            Code = Code,
            DisplayName = DisplayName,
            Kind = Kind,
            IsOutbreakEligible = IsOutbreakEligible,
            VisualHint = VisualHint,
            AffectedCategories = string.Join(',', AffectedCategories),
            EnvironmentScope = string.Join(',', EnvironmentScope),
            PreventiveTips = string.Join('\n', PreventiveTips),
            CreatedAt = now,
            UpdatedAt = now
        };
    }
}

/// <summary>
/// Catálogo cerrado de las 20 afecciones visuales más comunes en huertas urbanas y plantas de hogar en Argentina.
/// Incluye 15 enfermedades/plagas elegibles para focos zonales y 5 factores abióticos no contagiosos para evitar falsos positivos.
/// </summary>
public static class PlantConditionCatalog
{
    public const string KindFungal = "fungal";
    public const string KindPest = "pest";
    public const string KindAbiotic = "abiotic";

    private static readonly string[] AllCategories =
    [
        SpeciesCategoryNormalizer.Vegetable,
        SpeciesCategoryNormalizer.Aromatic,
        SpeciesCategoryNormalizer.Fruit,
        SpeciesCategoryNormalizer.Flower,
        SpeciesCategoryNormalizer.Indoor,
        SpeciesCategoryNormalizer.Succulent
    ];

    private static readonly string[] NonSucculentCategories =
    [
        SpeciesCategoryNormalizer.Vegetable,
        SpeciesCategoryNormalizer.Aromatic,
        SpeciesCategoryNormalizer.Fruit,
        SpeciesCategoryNormalizer.Flower,
        SpeciesCategoryNormalizer.Indoor
    ];

    private static readonly string[] OutdoorGardenCategories =
    [
        SpeciesCategoryNormalizer.Vegetable,
        SpeciesCategoryNormalizer.Aromatic,
        SpeciesCategoryNormalizer.Fruit,
        SpeciesCategoryNormalizer.Flower
    ];

    private static readonly string[] AllEnvironments = ["outdoor", "covered", "indoor"];
    private static readonly string[] ExposedEnvironments = ["outdoor", "covered"];

    public static readonly IReadOnlyList<PlantConditionDefinition> All =
    [
        // --- 8 enfermedades fúngicas elegibles para focos ---
        new(
            Code: "powdery_mildew",
            DisplayName: "Oídio",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "polvillo o felpa blanco-grisácea sobre hojas o tallos",
            AffectedCategories: NonSucculentCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Regá directo al sustrato sin mojar las hojas, preferentemente por la mañana.",
                "Mejorá la ventilación y dejá espacio entre macetas para bajar la humedad estancada.",
                "Retirá las hojas muy afectadas con tijera limpia para frenar la propagación."
            ]),
        new(
            Code: "downy_mildew",
            DisplayName: "Mildiu",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "manchas amarillas arriba y pelusa gris o violácea en el envés de las hojas",
            AffectedCategories: OutdoorGardenCategories,
            EnvironmentScope: ExposedEnvironments,
            PreventiveTips:
            [
                "Evitá mojar el follaje y suspendé riegos si hubo lluvias recientes.",
                "Asegurá buena circulación de aire y luz natural en plantas de exterior o balcón.",
                "Revisá el envés de las hojas inferiores y quitá las que muestren manchas húmedas."
            ]),
        new(
            Code: "rust",
            DisplayName: "Roya",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "pústulas o puntitos anaranjados, amarillos o color óxido en el envés de las hojas",
            AffectedCategories: OutdoorGardenCategories,
            EnvironmentScope: ExposedEnvironments,
            PreventiveTips:
            [
                "Evitá el riego por aspersión y mantené seco el follaje durante la noche.",
                "Retirá hojas caídas o con pústulas anaranjadas y no las uses para compost.",
                "Revisá tus plantas cercanas cada 2 o 3 días mientras siga el clima húmedo."
            ]),
        new(
            Code: "botrytis",
            DisplayName: "Moho gris (Botrytis)",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "podredumbre blanda cubierta por moho gris afelpado en flores, frutos o tallos",
            AffectedCategories: NonSucculentCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Retirá flores marchitas, frutos dañados y restos húmedos sobre el sustrato.",
                "Ventilá bien el sector y reducí el exceso de humedad ambiental.",
                "Evitá encharcamientos y riegos tardíos en días frescos y nublados."
            ]),
        new(
            Code: "leaf_spot",
            DisplayName: "Mancha foliar",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "manchas circulares marrones o negras, a veces con borde amarillo en las hojas",
            AffectedCategories: NonSucculentCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Regá solo la base de la planta para evitar salpicaduras entre hojas.",
                "Retirá hojas muy manchadas y limpiá la tijera después de podar.",
                "Revisá que el sustrato drene bien y evitá amontonar macetas."
            ]),
        new(
            Code: "anthracnose",
            DisplayName: "Antracnosis",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "lesiones oscuras hundidas en hojas, tallos jóvenes o frutos",
            AffectedCategories: [SpeciesCategoryNormalizer.Vegetable, SpeciesCategoryNormalizer.Fruit, SpeciesCategoryNormalizer.Flower, SpeciesCategoryNormalizer.Indoor],
            EnvironmentScope: ExposedEnvironments,
            PreventiveTips:
            [
                "Evitá mojar hojas y frutos al regar, sobre todo en jornadas cálidas y húmedas.",
                "Quitá partes dañadas y restos vegetales de la superficie de la maceta.",
                "Mantené buena ventilación y separá ejemplares con lesiones visibles."
            ]),
        new(
            Code: "sooty_mold",
            DisplayName: "Fumagina (negrilla)",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "capa negra parecida a hollín sobre hojas o tallos, a menudo pegajosa",
            AffectedCategories: NonSucculentCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Revisá brotes y envés de hojas: suele aparecer junto con pulgones, cochinillas o mosca blanca.",
                "Limpiá suavemente las hojas con un paño húmedo con agua limpia para recuperar luz.",
                "Controlá la presencia de hormigas en tallos y mejorá la aireación."
            ]),
        new(
            Code: "blight",
            DisplayName: "Tizón foliar",
            Kind: KindFungal,
            IsOutbreakEligible: true,
            VisualHint: "manchas oscuras irregulares que avanzan rápido y secan hojas y tallos",
            AffectedCategories: [SpeciesCategoryNormalizer.Vegetable, SpeciesCategoryNormalizer.Fruit],
            EnvironmentScope: ExposedEnvironments,
            PreventiveTips:
            [
                "Revisá tomates, papas y hortalizas tras lluvias o noches húmedas.",
                "Retirá cuanto antes las hojas inferiores con manchas oscuras y evitá mojar el follaje.",
                "Colocá acolchado seco sobre la tierra para evitar salpicaduras al regar."
            ]),

        // --- 7 plagas comunes elegibles para focos ---
        new(
            Code: "aphids",
            DisplayName: "Pulgones",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "pequeños insectos blandos verdes, negros o amarillos agrupados en brotes tiernos",
            AffectedCategories: AllCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Revisá brotes nuevos, pimpollos y el envés de las hojas tiernas.",
                "Si ves pocos ejemplares, retiralos con agua a presión suave o un paño húmedo.",
                "Evitá excesos de fertilizante rico en nitrógeno y observá si suben hormigas."
            ]),
        new(
            Code: "mealybugs",
            DisplayName: "Cochinilla",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "copitos blancos algodonosos o escuditos marrones pegados en tallos y axilas",
            AffectedCategories: AllCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Inspeccioná axilas de hojas, tallos, nervaduras y base de suculentas o cactus.",
                "Aislá preventivamente las plantas que muestren copos algodonosos o melaza pegajosa.",
                "Retirá ejemplares visibles de forma manual con un hisopo o paño húmedo."
            ]),
        new(
            Code: "spider_mites",
            DisplayName: "Arañuela roja",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "punteado amarillento o plateado muy fino en hojas y telarañas tenues en el envés",
            AffectedCategories: AllCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Revisá el envés de las hojas, especialmente en ambientes secos o días de mucho calor.",
                "Aumentá la humedad ambiental si la especie lo tolera y limpiá el polvo de las hojas.",
                "Evitá el estrés hídrico prolongado y aislá plantas con telarañas finas."
            ]),
        new(
            Code: "whiteflies",
            DisplayName: "Mosca blanca",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "pequeños insectos blancos en el envés que revolotean al mover la planta",
            AffectedCategories: NonSucculentCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Sacudí suavemente las hojas y revisá el envés en busca de insectos blancos o escamas diminutas.",
                "Mejorá la ventilación y revisá plantas recién traídas antes de juntarlas con las demás.",
                "Limpiá hojas pegajosas con agua para evitar que aparezca fumagina."
            ]),
        new(
            Code: "thrips",
            DisplayName: "Trips",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "manchas plateadas con puntitos negros diminutos y deformación en hojas o flores",
            AffectedCategories: NonSucculentCategories,
            EnvironmentScope: AllEnvironments,
            PreventiveTips:
            [
                "Inspeccioná flores, brotes tiernos y envés de hojas en busca de manchas plateadas.",
                "Retirá flores muy dañadas y separá las plantas sospechosas de las sanas.",
                "Mantené limpio el entorno de macetas y evitá el estrés por calor seco."
            ]),
        new(
            Code: "leaf_miners",
            DisplayName: "Minador de hojas",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "túneles o caminitos blanquecinos serpenteantes dibujados dentro de las hojas",
            AffectedCategories: OutdoorGardenCategories,
            EnvironmentScope: ExposedEnvironments,
            PreventiveTips:
            [
                "Revisá hojas jóvenes de cítricos, tomates, acelga y aromáticas en busca de galerías claras.",
                "Retirá las hojas más afectadas para cortar el ciclo de la larva dentro del tejido.",
                "Mantené revisiones semanales mientras continúen las temperaturas templadas."
            ]),
        new(
            Code: "caterpillars_slugs",
            DisplayName: "Orugas, babosas o caracoles",
            Kind: KindPest,
            IsOutbreakEligible: true,
            VisualHint: "hojas comidas con agujeros irregulares, bordes mordidos o rastros brillantes",
            AffectedCategories: OutdoorGardenCategories,
            EnvironmentScope: ExposedEnvironments,
            PreventiveTips:
            [
                "Revisá debajo de las macetas, bordes húmedos y envés de hojas al atardecer o tras la lluvia.",
                "Retirá manualmente orugas, babosas o caracoles y evitá dejar restos vegetales húmedos.",
                "Regá por la mañana para que la superficie del sustrato llegue seca a la noche."
            ]),

        // --- 5 condiciones abióticas (NO disparan focos comunitarios) ---
        new(
            Code: "overwatering_root_rot",
            DisplayName: "Exceso de riego o pudrición radicular",
            Kind: KindAbiotic,
            IsOutbreakEligible: false,
            VisualHint: "amarilleo generalizado, tallo blando u oscuro en la base o marchitez con tierra húmeda",
            AffectedCategories: [],
            EnvironmentScope: [],
            PreventiveTips:
            [
                "Comprobá la humedad del sustrato en profundidad antes de volver a regar.",
                "Verificá que la maceta drene bien y vaciá el agua acumulada en el plato."
            ]),
        new(
            Code: "underwatering",
            DisplayName: "Déficit de riego o deshidratación",
            Kind: KindAbiotic,
            IsOutbreakEligible: false,
            VisualHint: "hojas decaídas, arrugadas o bordes secos con sustrato muy seco",
            AffectedCategories: [],
            EnvironmentScope: [],
            PreventiveTips:
            [
                "Revisá la humedad del sustrato y rehidratá de forma gradual sin encharcar.",
                "Ajustá la frecuencia de riego según el calor y la exposición de la planta."
            ]),
        new(
            Code: "sunburn_heat_stress",
            DisplayName: "Quemadura solar o estrés por calor",
            Kind: KindAbiotic,
            IsOutbreakEligible: false,
            VisualHint: "manchas secas blanquecinas o marrones en zonas expuestas al sol directo intenso",
            AffectedCategories: [],
            EnvironmentScope: [],
            PreventiveTips:
            [
                "Protegé la planta del sol directo en las horas de mayor radiación.",
                "Evitá mojar las hojas al sol y revisá si necesita media sombra."
            ]),
        new(
            Code: "cold_frost_damage",
            DisplayName: "Daño por frío o helada",
            Kind: KindAbiotic,
            IsOutbreakEligible: false,
            VisualHint: "hojas oscurecidas, traslúcidas o quemadas tras noches frías",
            AffectedCategories: [],
            EnvironmentScope: [],
            PreventiveTips:
            [
                "Resguardá las plantas sensibles durante madrugadas frías o con alerta de helada.",
                "Evitá podar de inmediato tejido afectado hasta confirmar qué brotes se recuperan."
            ]),
        new(
            Code: "nutrient_deficiency",
            DisplayName: "Carencia nutricional (clorosis)",
            Kind: KindAbiotic,
            IsOutbreakEligible: false,
            VisualHint: "hojas amarillentas con nervaduras verdes o crecimiento débil sin signos de plaga",
            AffectedCategories: [],
            EnvironmentScope: [],
            PreventiveTips:
            [
                "Revisá cuándo renovaste el sustrato o abonaste por última vez.",
                "Descartá primero problemas de riego o drenaje antes de incorporar abono."
            ])
    ];

    public static readonly IReadOnlyList<PlantConditionDefinition> OutbreakEligible =
        All.Where(c => c.IsOutbreakEligible).ToArray();

    private static readonly Dictionary<string, PlantConditionDefinition> ByCode =
        All.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        // Oídio
        ["oidio"] = "powdery_mildew",
        ["oidium"] = "powdery_mildew",
        ["cenicilla"] = "powdery_mildew",
        ["polvo blanco"] = "powdery_mildew",
        ["powdery mildew"] = "powdery_mildew",

        // Mildiu
        ["mildiu"] = "downy_mildew",
        ["mildew"] = "downy_mildew",
        ["downy mildew"] = "downy_mildew",

        // Roya
        ["roya"] = "rust",
        ["herrumbre"] = "rust",

        // Botrytis
        ["botritis"] = "botrytis",
        ["moho gris"] = "botrytis",
        ["podredumbre gris"] = "botrytis",
        ["gray mold"] = "botrytis",
        ["grey mold"] = "botrytis",

        // Mancha foliar
        ["mancha foliar"] = "leaf_spot",
        ["manchas foliares"] = "leaf_spot",
        ["cercospora"] = "leaf_spot",
        ["septoria"] = "leaf_spot",
        ["alternaria"] = "leaf_spot",
        ["leaf spot"] = "leaf_spot",

        // Antracnosis
        ["antracnosis"] = "anthracnose",

        // Fumagina
        ["fumagina"] = "sooty_mold",
        ["negrilla"] = "sooty_mold",
        ["hollin"] = "sooty_mold",
        ["sooty mold"] = "sooty_mold",

        // Tizón
        ["tizon"] = "blight",
        ["tizon foliar"] = "blight",
        ["tizon tardio"] = "blight",
        ["tizon temprano"] = "blight",
        ["early blight"] = "blight",
        ["late blight"] = "blight",

        // Pulgones
        ["pulgon"] = "aphids",
        ["pulgones"] = "aphids",
        ["afido"] = "aphids",
        ["afidos"] = "aphids",
        ["aphid"] = "aphids",

        // Cochinilla
        ["cochinilla"] = "mealybugs",
        ["cochinillas"] = "mealybugs",
        ["cochinilla algodonosa"] = "mealybugs",
        ["escama"] = "mealybugs",
        ["escamas"] = "mealybugs",
        ["mealybug"] = "mealybugs",
        ["scale"] = "mealybugs",

        // Arañuela roja
        ["aranuela"] = "spider_mites",
        ["aranuela roja"] = "spider_mites",
        ["arana roja"] = "spider_mites",
        ["acaros"] = "spider_mites",
        ["acaro"] = "spider_mites",
        ["spider mite"] = "spider_mites",
        ["spider mites"] = "spider_mites",

        // Mosca blanca
        ["mosca blanca"] = "whiteflies",
        ["mosquita blanca"] = "whiteflies",
        ["moscas blancas"] = "whiteflies",
        ["whitefly"] = "whiteflies",

        // Trips
        ["trip"] = "thrips",
        ["trips"] = "thrips",

        // Minador
        ["minador"] = "leaf_miners",
        ["minadores"] = "leaf_miners",
        ["minador de hojas"] = "leaf_miners",
        ["leaf miner"] = "leaf_miners",
        ["leaf miners"] = "leaf_miners",

        // Orugas / babosas / caracoles
        ["oruga"] = "caterpillars_slugs",
        ["orugas"] = "caterpillars_slugs",
        ["babosa"] = "caterpillars_slugs",
        ["babosas"] = "caterpillars_slugs",
        ["caracol"] = "caterpillars_slugs",
        ["caracoles"] = "caterpillars_slugs",
        ["caterpillar"] = "caterpillars_slugs",
        ["caterpillars"] = "caterpillars_slugs",
        ["slug"] = "caterpillars_slugs",
        ["slugs"] = "caterpillars_slugs",

        // Abióticos
        ["exceso de riego"] = "overwatering_root_rot",
        ["pudricion radicular"] = "overwatering_root_rot",
        ["pudricion de raices"] = "overwatering_root_rot",
        ["root rot"] = "overwatering_root_rot",
        ["overwatering"] = "overwatering_root_rot",

        ["falta de riego"] = "underwatering",
        ["deficit de riego"] = "underwatering",
        ["deshidratacion"] = "underwatering",
        ["estres hidrico"] = "underwatering",
        ["underwatering"] = "underwatering",

        ["quemadura solar"] = "sunburn_heat_stress",
        ["estres por calor"] = "sunburn_heat_stress",
        ["golpe de calor"] = "sunburn_heat_stress",
        ["sunburn"] = "sunburn_heat_stress",
        ["heat stress"] = "sunburn_heat_stress",

        ["dano por frio"] = "cold_frost_damage",
        ["helada"] = "cold_frost_damage",
        ["frio"] = "cold_frost_damage",
        ["frost damage"] = "cold_frost_damage",
        ["cold damage"] = "cold_frost_damage",

        ["carencia nutricional"] = "nutrient_deficiency",
        ["deficiencia nutricional"] = "nutrient_deficiency",
        ["clorosis"] = "nutrient_deficiency",
        ["nutrient deficiency"] = "nutrient_deficiency"
    };

    private static readonly HashSet<string> EmptyMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "none",
        "null",
        "ninguna",
        "ninguno",
        "sana",
        "saludable",
        "healthy",
        "uncertain",
        "unknown",
        "desconocida",
        "desconocido",
        "indeterminada",
        "indeterminado"
    };

    /// <summary>Normaliza un código o nombre de afección al código canónico del catálogo, o null si no aplica/no existe.</summary>
    public static string? NormalizeCode(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return null;
        }

        var folded = SpeciesCategoryNormalizer.FoldToAsciiLower(rawCode);
        if (folded.Length == 0 || EmptyMarkers.Contains(folded))
        {
            return null;
        }

        var snake = folded.Replace('-', '_').Replace(' ', '_');
        if (ByCode.TryGetValue(snake, out var exact))
        {
            return exact.Code;
        }

        if (Synonyms.TryGetValue(folded, out var mapped)
            || Synonyms.TryGetValue(folded.Replace('_', ' '), out mapped))
        {
            return mapped;
        }

        return null;
    }

    public static bool TryGet(string? rawCode, out PlantConditionDefinition definition)
    {
        var normalized = NormalizeCode(rawCode);
        if (normalized is not null && ByCode.TryGetValue(normalized, out var found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    /// <summary>
    /// Determina si una planta es susceptible a recibir alerta por un foco de una condición elegible.
    /// Evita falsos positivos como alertar por oídio de huerta a quien solo tiene un cactus de interior.
    /// </summary>
    public static bool AffectsPlant(
        PlantConditionDefinition condition,
        string? rawSpeciesCategory,
        string? plantEnvironment,
        bool exactSpeciesMatch = false)
    {
        if (!condition.IsOutbreakEligible)
        {
            return false;
        }

        if (exactSpeciesMatch)
        {
            return true;
        }

        var normalizedEnv = plantEnvironment?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(normalizedEnv)
            && condition.EnvironmentScope.Count > 0
            && !condition.EnvironmentScope.Contains(normalizedEnv, StringComparer.OrdinalIgnoreCase))
        {
            return false;
        }

        var normalizedCategory = SpeciesCategoryNormalizer.Normalize(rawSpeciesCategory);
        if (normalizedCategory is not null)
        {
            return condition.AffectedCategories.Contains(normalizedCategory, StringComparer.OrdinalIgnoreCase);
        }

        // Si la especie fue cargada sin categoría reconocible, solo avisamos para plagas generalistas
        // (que cubren todas las categorías) y cuando el ambiente no fue excluido.
        return condition.AffectedCategories.Count >= AllCategories.Length;
    }

    /// <summary>Lista compacta de códigos y pistas visuales para el prompt del analizador de IA.</summary>
    public static string BuildPromptReference() =>
        string.Join(
            "; ",
            All.Select(c => $"{c.Code} ({c.DisplayName}: {c.VisualHint})"));
}
