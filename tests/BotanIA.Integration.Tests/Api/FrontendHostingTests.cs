using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace BotanIA.Integration.Tests.Api;

public sealed class FrontendHostingTests : IDisposable
{
    private const string IndexHtml = "<!doctype html><html><body>Angular test app</body></html>";
    private readonly string webRoot = Path.Combine(Path.GetTempPath(), "botania-web-" + Guid.NewGuid());

    public FrontendHostingTests()
    {
        Directory.CreateDirectory(webRoot);
        File.WriteAllText(Path.Combine(webRoot, "index.html"), IndexHtml);
        File.WriteAllText(Path.Combine(webRoot, "main-test.js"), "console.log('Angular asset');");
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/plantas")]
    [InlineData("/plantas/nueva?paso=1")]
    [InlineData("/apiary")]
    public async Task ProductionServesAngularForBrowserNavigation(string path)
    {
        using var factory = CreateFactory();
        using var client = factory.Client();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(IndexHtml, await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoCache);
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/missing")]
    [InlineData("/API/missing")]
    [InlineData("/hubs")]
    [InlineData("/hubs/missing")]
    [InlineData("/health/missing")]
    [InlineData("/swagger")]
    [InlineData("/swagger/index.html")]
    [InlineData("/missing.js")]
    public async Task MissingServerRoutesAndAssetsNeverReturnAngular(string path)
    {
        using var factory = CreateFactory();
        using var client = factory.Client();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Angular test app", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ProductionServesAssetsAndRevalidatesIndex()
    {
        using var factory = CreateFactory();
        using var client = factory.Client();

        using var asset = await client.GetAsync("/main-test.js");
        using var index = await client.GetAsync("/index.html");
        using var head = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/plantas"));

        Assert.Equal(HttpStatusCode.OK, asset.StatusCode);
        Assert.Equal("console.log('Angular asset');", await asset.Content.ReadAsStringAsync());
        Assert.Equal(IndexHtml, await index.Content.ReadAsStringAsync());
        Assert.True(index.Headers.CacheControl?.NoCache);
        Assert.Equal(HttpStatusCode.OK, head.StatusCode);
        Assert.Empty(await head.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task NonGetNavigationDoesNotReturnTheSpa()
    {
        using var factory = CreateFactory();
        using var client = factory.Client();

        using var response = await client.PostAsync("/plantas", new StringContent("{}"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("Angular test app", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task HealthProbeWorksWithoutAuthenticationOrExternalServices(string environment)
    {
        using var factory = CreateFactory(environment);
        using var client = factory.Client();

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("Angular test app", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/plantas")]
    [InlineData("/main-test.js")]
    public async Task DevelopmentKeepsAngularOnItsOwnServer(string path)
    {
        using var factory = CreateFactory("Development");
        using var client = factory.Client();

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task HostingDoesNotOverrideAuthenticationForTheApiOrSignalR()
    {
        using var factory = CreateFactory();
        using var client = factory.Client();

        using var api = await client.GetAsync("/api/users/me");
        using var hub = await client.PostAsync("/hubs/devices/negotiate?negotiateVersion=1", null);

        Assert.Equal(HttpStatusCode.Unauthorized, api.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, hub.StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.TemporaryRedirect)]
    public async Task ForwardedHttpsRequiresTheExplicitHostingOptIn(bool enabled, HttpStatusCode expected)
    {
        using var factory = CreateFactory();
        using var app = factory.WithWebHostBuilder(builder =>
        {
            // This is the host setting populated by ASPNETCORE_FORWARDEDHEADERS_ENABLED.
            builder.UseSetting("FORWARDEDHEADERS_ENABLED", enabled.ToString());
            builder.ConfigureServices(services => services.Configure<HttpsRedirectionOptions>(
                options => options.HttpsPort = 443));
        });
        using var client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "203.0.113.10");

        using var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
        if (!enabled)
        {
            Assert.Equal("https", response.Headers.Location?.Scheme);
        }
    }

    private ApiTestFactory CreateFactory(string environment = "Production") =>
        new(environment: environment, webRootPath: webRoot);

    public void Dispose() => Directory.Delete(webRoot, recursive: true);
}
