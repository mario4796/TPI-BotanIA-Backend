using BotanIA.Application.Devices;

namespace BotanIA.Application.Tests.Devices;

public sealed class DeviceIdentityTests
{
    [Theory]
    [InlineData("esp32-botania-01")]
    [InlineData(" ESP32-BOTANIA-01 ")]
    public void queAlEscribirOEscanearUnIdentificadorObtengaElMismoId(string input) =>
        Assert.Equal(DeviceIdentity.PrototypeId, DeviceIdentity.Normalize(input));

    [Theory]
    [InlineData(" ESP32-BOTANIA-02 ", "esp32-botania-02")]
    [InlineData("esp32-botania-99", "esp32-botania-99")]
    public void queAlRecibirOtrosIdentificadoresValidosLosAcepte(string input, string expected) =>
        Assert.Equal(expected, DeviceIdentity.Normalize(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("esp32-otro")]
    [InlineData("esp32-botania-00")]
    [InlineData("esp32-botania-2")]
    [InlineData("esp32-botania-100")]
    [InlineData("esp32-botania-02/telemetry")]
    [InlineData("https://example.com/esp32-botania-01")]
    public void queAlRecibirUnIdentificadorDesconocidoLoRechace(string? input) =>
        Assert.Throws<DeviceException>(() => DeviceIdentity.Normalize(input));
}
