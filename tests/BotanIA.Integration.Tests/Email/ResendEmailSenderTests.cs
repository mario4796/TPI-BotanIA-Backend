using System.Net;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Infrastructure.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BotanIA.Integration.Tests.Email;

public sealed class ResendEmailSenderTests
{
    [Fact]
    public async Task queAlEnviarCorrectamentePorHttpsRetorneSentConMessageId()
    {
        HttpRequestMessage? captured = null;
        string? capturedBody = null;
        var handler = new StubHandler(async req =>
        {
            captured = req;
            capturedBody = await req.Content!.ReadAsStringAsync();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"id":"re_abc123"}""", Encoding.UTF8, "application/json")
            };
        });

        var sender = BuildSender(handler, new EmailOptions
        {
            Enabled = true,
            BaseUrl = "https://api.resend.com",
            ApiKey = "re_secret_key",
            FromAddress = "alertas@botania.app",
            FromName = "BotanIA"
        });

        var result = await sender.SendAsync(new EmailMessage(
            ToEmail: "ana@example.com",
            Subject: "Alerta de riego",
            HtmlBody: "<p>Hola</p>",
            TextBody: "Hola",
            IdempotencyKey: "notif-123"));

        Assert.Equal(EmailSendOutcome.Sent, result.Outcome);
        Assert.Equal("re_abc123", result.ProviderMessageId);
        Assert.NotNull(captured);
        Assert.Equal("https://api.resend.com/emails", captured!.RequestUri!.ToString());
        Assert.Equal("Bearer", captured.Headers.Authorization!.Scheme);
        Assert.Equal("re_secret_key", captured.Headers.Authorization.Parameter);
        Assert.Equal("notif-123", captured.Headers.GetValues("Idempotency-Key").Single());
        using var parsed = JsonDocument.Parse(capturedBody!);
        Assert.Equal("BotanIA <alertas@botania.app>", parsed.RootElement.GetProperty("from").GetString());
    }

    [Fact]
    public async Task queAnte422RetornePermanentFailureParaCortarReintentos()
    {
        var handler = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = new StringContent("""{"message":"Invalid recipient email"}""", Encoding.UTF8, "application/json")
        }));

        var sender = BuildSender(handler, EnabledOptions());
        var result = await sender.SendAsync(new EmailMessage("bad@invalid", "Sub", "<p>x</p>", "x"));

        Assert.Equal(EmailSendOutcome.PermanentFailure, result.Outcome);
        Assert.Contains("Invalid recipient email", result.ErrorMessage);
    }

    [Fact]
    public async Task queAnte429ORedCaidaRetorneTransientFailure()
    {
        var rateLimited = new StubHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Content = new StringContent("""{"message":"Rate limit exceeded"}""", Encoding.UTF8, "application/json")
        }));

        var res429 = await BuildSender(rateLimited, EnabledOptions())
            .SendAsync(new EmailMessage("ana@example.com", "Sub", "<p>x</p>", "x"));
        Assert.Equal(EmailSendOutcome.TransientFailure, res429.Outcome);

        var networkDown = new StubHandler(_ => throw new HttpRequestException("TLS handshake failed"));
        var resNet = await BuildSender(networkDown, EnabledOptions())
            .SendAsync(new EmailMessage("ana@example.com", "Sub", "<p>x</p>", "x"));
        Assert.Equal(EmailSendOutcome.TransientFailure, resNet.Outcome);
    }

    [Fact]
    public async Task queSiEstaDeshabilitadoORechazaHttpInseguroRetorneNotConfiguredSinLlamarRed()
    {
        var called = false;
        var handler = new StubHandler(_ =>
        {
            called = true;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        var disabled = await BuildSender(handler, new EmailOptions { Enabled = false })
            .SendAsync(new EmailMessage("ana@example.com", "Sub", "<p>x</p>", "x"));
        Assert.Equal(EmailSendOutcome.NotConfigured, disabled.Outcome);

        var insecureUrl = await BuildSender(handler, new EmailOptions
        {
            Enabled = true,
            BaseUrl = "http://api.resend.com",
            ApiKey = "re_key",
            FromAddress = "alertas@botania.app"
        }).SendAsync(new EmailMessage("ana@example.com", "Sub", "<p>x</p>", "x"));
        Assert.Equal(EmailSendOutcome.NotConfigured, insecureUrl.Outcome);
        Assert.False(called);
    }

    private static EmailOptions EnabledOptions() => new()
    {
        Enabled = true,
        BaseUrl = "https://api.resend.com",
        ApiKey = "re_test_key",
        FromAddress = "alertas@botania.app"
    };

    private static ResendEmailSender BuildSender(HttpMessageHandler handler, EmailOptions opts) =>
        new(new HttpClient(handler), Options.Create(opts), NullLogger<ResendEmailSender>.Instance);

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request);
    }
}
