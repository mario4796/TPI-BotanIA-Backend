using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Devices;

// Optional LAN clock for offline demos. MQTT commands retain their normal expiry checks.
public sealed class LocalMqttTimeServer(IOptions<MqttOptions> options, TimeProvider clock,
    ILogger<LocalMqttTimeServer> logger) : BackgroundService
{
    private UdpClient? server;

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.LocalTimeServerEnabled) return Task.CompletedTask;
        if (!settings.Enabled || settings.UseTls)
            throw new InvalidOperationException("El reloj local requiere Mqtt:Enabled=true y Mqtt:UseTls=false.");
        if (clock.GetUtcNow().ToUnixTimeSeconds() < 1700000000)
            throw new InvalidOperationException("Corregí la fecha y hora de Windows antes de iniciar el reloj local.");
        server = new UdpClient(AddressFamily.InterNetwork);
        try
        {
            server.ExclusiveAddressUse = true;
            server.Client.Bind(new IPEndPoint(IPAddress.Any, 123));
        }
        catch (SocketException error)
        {
            server.Dispose();
            server = null;
            throw new InvalidOperationException("No se pudo abrir UDP123 para el ESP32. Revisá si otro NTP ocupa el puerto. No inicies el reloj Python junto al backend.", error);
        }
        logger.LogInformation("Reloj local del ESP32 habilitado en UDP123; usa la fecha y hora de la notebook.");
        return base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (server is null) return;
        using (server)
        {
            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    UdpReceiveResult request;
                    try { request = await server.ReceiveAsync(stoppingToken); }
                    catch (SocketException error) when (error.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionRefused)
                    { continue; } // Windows can report an ICMP reply from a client that disconnected.
                    var received = clock.GetUtcNow();
                    if (!IsLocalAddress(request.RemoteEndPoint.Address)) continue;
                    var response = CreateResponse(request.Buffer, received, clock.GetUtcNow());
                    if (response is null) continue;
                    try { await server.SendAsync(response, request.RemoteEndPoint, stoppingToken); }
                    catch (SocketException) { /* A disconnected client must not stop the API. */ }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        }
    }

    public static bool IsLocalAddress(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] is 10 or 127 || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
            || (bytes[0] == 192 && bytes[1] == 168) || (bytes[0] == 169 && bytes[1] == 254);
    }

    public static byte[]? CreateResponse(ReadOnlySpan<byte> request, DateTimeOffset received, DateTimeOffset transmitted)
    {
        if (request.Length != 48 || (request[0] & 7) != 3 || ((request[0] >> 3) & 7) is not (3 or 4)
            || received.ToUnixTimeSeconds() < 1700000000 || transmitted.ToUnixTimeSeconds() < 1700000000) return null;
        var response = new byte[48];
        response[0] = (byte)((request[0] & 0x38) | 4);
        response[1] = 2;
        response[2] = 6;
        response[3] = 236;
        BinaryPrimitives.WriteUInt32BigEndian(response.AsSpan(8), 1u << 16);
        "LOCL"u8.CopyTo(response.AsSpan(12));
        WriteStamp(response.AsSpan(16), received);
        request.Slice(40, 8).CopyTo(response.AsSpan(24));
        WriteStamp(response.AsSpan(32), received);
        WriteStamp(response.AsSpan(40), transmitted);
        return response;
    }

    private static void WriteStamp(Span<byte> target, DateTimeOffset time)
    {
        var unixTicks = time.UtcTicks - DateTimeOffset.UnixEpoch.UtcTicks;
        BinaryPrimitives.WriteUInt32BigEndian(target, unchecked((uint)(unixTicks / TimeSpan.TicksPerSecond + 2208988800L)));
        BinaryPrimitives.WriteUInt32BigEndian(target[4..], (uint)((unixTicks % TimeSpan.TicksPerSecond) * (1L << 32) / TimeSpan.TicksPerSecond));
    }
}
