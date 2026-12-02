using Microsoft.Extensions.Configuration;

namespace BotanIA.Infrastructure.Devices;

public static class MqttProfileConfiguration
{
    public static IConfigurationSection Select(IConfiguration configuration)
    {
        var root = configuration.GetSection(MqttOptions.SectionName);
        var name = root["ActiveProfile"];
        // Existing deployments and tests can continue using one flat Mqtt section.
        if (string.IsNullOrWhiteSpace(name)) return root;
        if (!name.Equals("EMQX", StringComparison.OrdinalIgnoreCase)
            && !name.Equals("Mosquitto", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Mqtt:ActiveProfile debe ser EMQX o Mosquitto.");
        var profile = root.GetSection($"Profiles:{name}");
        if (!profile.Exists())
            throw new InvalidOperationException("Falta el perfil MQTT seleccionado en Mqtt:Profiles.");
        // Bind only the selected section; never inherit credentials from the other broker.
        return profile;
    }
}
