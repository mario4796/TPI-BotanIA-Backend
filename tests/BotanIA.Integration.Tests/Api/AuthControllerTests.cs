using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Auth;
using BotanIA.Application.Auth.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class AuthControllerTests
{
    [Fact]
    public async Task queAlIniciarSesionRetorneElUsuarioYLaCookieSinExponerElToken()
    {
        using var app = new ApiTestFactory();
        var user = new AppUserDto { Id = Guid.NewGuid(), Email = "ana@botania.test", DisplayName = "Ana" };
        app.Auth.Setup(s => s.LoginAsync(It.Is<LoginRequestDto>(r => r.Email == "ana@botania.test" && r.RememberMe), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthResponseDto { Token = "token-secreto-de-prueba", User = user });
        using var client = app.Client();

        var response = await client.PostAsJsonAsync("/api/accounts/login", new LoginRequestDto
        {
            Email = "ana@botania.test",
            Password = "secreta",
            RememberMe = true
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("botania.auth", response.Headers.GetValues("Set-Cookie").Single(), StringComparison.OrdinalIgnoreCase);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("token-secreto-de-prueba", body);
        Assert.Contains("ana@botania.test", body);
    }

    [Fact]
    public async Task queAlIniciarSesionConCredencialesInvalidasRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        app.Auth.Setup(s => s.LoginAsync(It.IsAny<LoginRequestDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AuthResponseDto?)null);
        using var client = app.Client();

        var response = await client.PostAsJsonAsync("/api/accounts/login", new LoginRequestDto
        {
            Email = "ana@botania.test",
            Password = "incorrecta"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task queAlIniciarSesionConCuentaSuspendidaRetorneProhibidoConAviso()
    {
        using var app = new ApiTestFactory();
        app.Auth.Setup(s => s.LoginAsync(It.IsAny<LoginRequestDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AccountSuspendedException());
        using var client = app.Client();

        var response = await client.PostAsJsonAsync("/api/accounts/login", new LoginRequestDto
        {
            Email = "ana@botania.test",
            Password = "secreta"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(
            "Tu cuenta ha sido suspendida. Comunicate con nuestro equipo de soporte.",
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task queAlRegistrarUnUsuarioRetorneSuEmailConEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        app.Auth.Setup(s => s.RegisterAsync(It.Is<RegisterRequestDto>(r => r.Email == "nueva@botania.test"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AuthResponseDto
            {
                Token = "token-que-no-debe-viajar",
                User = new AppUserDto { Email = "nueva@botania.test", DisplayName = "Nueva" }
            });
        using var client = app.Client();

        var response = await client.PostAsJsonAsync("/api/accounts/register", new RegisterRequestDto
        {
            Email = "nueva@botania.test",
            Password = "BotanIA#987!Segura",
            ConfirmPassword = "BotanIA#987!Segura",
            DisplayName = "Nueva",
            ProvinceId = "02",
            LocalityId = "1"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("nueva@botania.test", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task queAlRechazarElServicioElRegistroRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        app.Auth.Setup(s => s.RegisterAsync(It.IsAny<RegisterRequestDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("El email ya está registrado."));
        using var client = app.Client();

        var response = await client.PostAsJsonAsync("/api/accounts/register", new RegisterRequestDto
        {
            Email = "ana@botania.test",
            Password = "secreta",
            DisplayName = "Ana"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task queAlCerrarSesionRechaceAlAnonimoYAcepteAlUsuarioAutenticado()
    {
        using var app = new ApiTestFactory();
        using var anonymous = app.Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync("/api/accounts/logout", null)).StatusCode);

        using var client = app.AuthenticatedClient(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/accounts/logout", null)).StatusCode);
    }

    [Fact]
    public async Task queAlValidarCookieDeCuentaSuspendidaRechaceConNoAutorizado()
    {
        using var app = new ApiTestFactory();
        var suspendedUser = Guid.NewGuid();
        using var client = app.AuthenticatedClient(suspendedUser);
        app.AppUsers
            .Setup(r => r.IsEnabledAsync(suspendedUser, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/accounts/logout", null)).StatusCode);
    }
}
