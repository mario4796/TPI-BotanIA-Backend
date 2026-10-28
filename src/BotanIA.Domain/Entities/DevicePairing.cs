namespace BotanIA.Domain.Entities;

// Emitido por aprovisionamiento, nunca por un endpoint publico.
public sealed class DevicePairing
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ExternalId { get; set; } = null!;
    public string CodeHash { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
