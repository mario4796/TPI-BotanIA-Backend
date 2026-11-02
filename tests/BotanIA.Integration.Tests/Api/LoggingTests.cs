using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;

namespace BotanIA.Integration.Tests.Api;

public sealed class LoggingTests
{
    [Fact]
    public async Task RequestsIncludeStatusTimingAndCorrelationWithoutRequestSecrets()
    {
        var sink = new CapturingSink();
        using var factory = new ApiTestFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ILogEventSink>(sink)));
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        using var request = new HttpRequestMessage(HttpMethod.Post, "/logging-test-missing?secret=query-secret-value")
        {
            Content = new StringContent("body-secret-value")
        };
        request.Headers.Add("Cookie", "other=cookie-secret-value");
        request.Headers.Add("X-Api-Key", "header-secret-value");

        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var entry = Assert.Single(sink.Events, e => e.Properties.ContainsKey("RequestMethod"));
        Assert.Equal(LogEventLevel.Information, entry.Level);
        Assert.Equal("POST", Assert.IsType<ScalarValue>(entry.Properties["RequestMethod"]).Value);
        Assert.Equal("/logging-test-missing", Assert.IsType<ScalarValue>(entry.Properties["RequestPath"]).Value);
        Assert.Equal(404, Assert.IsType<ScalarValue>(entry.Properties["StatusCode"]).Value);
        Assert.True((double)Assert.IsType<ScalarValue>(entry.Properties["Elapsed"]).Value! >= 0);
        Assert.False(string.IsNullOrEmpty((string?)Assert.IsType<ScalarValue>(entry.Properties["RequestId"]).Value));
        Assert.False(string.IsNullOrEmpty((string?)Assert.IsType<ScalarValue>(entry.Properties["TraceId"]).Value));
        var captured = string.Join("\n", sink.Events.Select(e => e.RenderMessage() + string.Join(",", e.Properties)));
        foreach (var secret in new[] { "query-secret-value", "body-secret-value", "cookie-secret-value", "header-secret-value" })
            Assert.DoesNotContain(secret, captured);
    }

    [Fact]
    public void ExistingMicrosoftLoggersUseSerilogAndKeepStructuredProperties()
    {
        var sink = new CapturingSink();
        using var factory = new ApiTestFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(
            services => services.AddSingleton<ILogEventSink>(sink)));
        var deviceId = Guid.NewGuid();

        app.Services.GetRequiredService<ILogger<LoggingTests>>()
            .LogWarning("Dispositivo {DeviceId} sin conexion", deviceId);

        var entry = Assert.Single(sink.Events, e => e.Properties.ContainsKey("DeviceId"));
        Assert.Equal(LogEventLevel.Warning, entry.Level);
        Assert.Equal(deviceId, Assert.IsType<ScalarValue>(entry.Properties["DeviceId"]).Value);
        Assert.Equal("BotanIA.Api", Assert.IsType<ScalarValue>(entry.Properties["Application"]).Value);
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();
        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
