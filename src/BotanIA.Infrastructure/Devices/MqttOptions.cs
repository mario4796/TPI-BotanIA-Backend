namespace BotanIA.Infrastructure.Devices;

public sealed class MqttOptions
{
    public const string SectionName = "Mqtt";
    public bool Enabled { get; set; }
    public string Host { get; set; } = "";
    public int Port { get; set; } = 8883;
    public bool UseTls { get; set; } = true;
    public bool LocalTimeServerEnabled { get; set; }
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string ClientId { get; set; } = "botania-backend";
    public string TopicPrefix { get; set; } = "botania";
    public int OfflineAfterSeconds { get; set; } = 90;
    public int HistoryIntervalSeconds { get; set; } = 30;
}
