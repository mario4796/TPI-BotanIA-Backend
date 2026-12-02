using BotanIA.Infrastructure.Devices;
using Microsoft.Extensions.Configuration;

namespace BotanIA.Integration.Tests.Devices;

public sealed class MqttProfileConfigurationTests
{
    [Theory]
    [InlineData("EMQX", "cloud.example", true)]
    [InlineData("Mosquitto", "127.0.0.1", false)]
    public void SelectsOneProfileWithoutOverwritingTheOther(string active, string host, bool tls)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mqtt:ActiveProfile"] = active,
            ["Mqtt:Profiles:EMQX:Host"] = "cloud.example",
            ["Mqtt:Profiles:EMQX:UseTls"] = "true",
            ["Mqtt:Profiles:EMQX:Password"] = "cloud-test-only",
            ["Mqtt:Profiles:Mosquitto:Host"] = "127.0.0.1",
            ["Mqtt:Profiles:Mosquitto:UseTls"] = "false",
            ["Mqtt:Profiles:Mosquitto:LocalTimeServerEnabled"] = "true"
        }).Build();
        var options = MqttProfileConfiguration.Select(config).Get<MqttOptions>()!;
        Assert.Equal(host, options.Host);
        Assert.Equal(tls, options.UseTls);
        Assert.Equal(!tls, options.LocalTimeServerEnabled);
        Assert.Equal(active == "EMQX" ? "cloud-test-only" : "", options.Password);
        Assert.Equal("cloud-test-only", config["Mqtt:Profiles:EMQX:Password"]);
    }

    [Fact]
    public void LegacyConfigurationStillWorks()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Mqtt:Host"] = "legacy.example" }).Build();
        Assert.Equal("legacy.example", MqttProfileConfiguration.Select(config)["Host"]);
    }

    [Theory]
    [InlineData("Unknown")]
    [InlineData("EMQX")]
    public void MissingOrUnknownProfileDoesNotSilentlyFallBack(string active)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["Mqtt:ActiveProfile"] = active, ["Mqtt:Host"] = "legacy.example" }).Build();
        Assert.Throws<InvalidOperationException>(() => MqttProfileConfiguration.Select(config));
    }
}
