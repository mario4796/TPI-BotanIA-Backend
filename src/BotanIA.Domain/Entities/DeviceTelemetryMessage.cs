namespace BotanIA.Domain.Entities;

public sealed class DeviceTelemetryMessage
{
    public long Id { get; set; }
    public Guid DeviceId { get; set; }
    public Guid BootId { get; set; }
    public long Sequence { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public int? Rssi { get; set; }
}
