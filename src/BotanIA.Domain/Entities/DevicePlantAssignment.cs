namespace BotanIA.Domain.Entities;

public class DevicePlantAssignment //Une un dispositivo con una planta y guarda desde cuándo y hasta cuándo
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public Guid PlantId { get; set; }
    public int Channel { get; set; }
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UnassignedAt { get; set; }
}
