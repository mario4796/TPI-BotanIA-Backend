namespace BotanIA.Domain.Entities;

public class DeviceSensor //Una placa tiene varios sensores
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public string SensorKey { get; set; } = null!;
    public string MeasurementType { get; set; } = null!;
    public string Unit { get; set; } = null!;
    public string? CalibrationVersion { get; set; }
    public bool Enabled { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}