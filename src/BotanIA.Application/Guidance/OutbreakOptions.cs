namespace BotanIA.Application.Guidance;

public sealed class OutbreakOptions
{
    public const string SectionName = "Outbreaks";

    /// <summary>Cantidad mínima de usuarios propietarios distintos en la misma localidad para activar un foco.</summary>
    public int MinDistinctUsers { get; set; } = 3;

    /// <summary>Ventana deslizante en días hacia atrás para considerar diagnósticos recientes.</summary>
    public int WindowDays { get; set; } = 14;

    /// <summary>Confianza mínima (0..1) exigida al diagnóstico de IA para contabilizar el caso.</summary>
    public decimal MinConfidence { get; set; } = 0.70m;

    /// <summary>Días de vigencia del foco activo desde el último caso detectado.</summary>
    public int ExpirationDays { get; set; } = 14;
}
