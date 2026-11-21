using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BotanIA.Application.Users.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class UsersControllerTests
{
    [Fact]
    public async Task queAlConsultarMiPerfilSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        using var client = app.Client();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);
        app.Users.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarMiPerfilRetorneElEmailConEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Users.Setup(s => s.GetProfileAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfileDto { Id = user, Email = "ana@botania.test", DisplayName = "Ana" });
        using var client = app.AuthenticatedClient(user);

        var response = await client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ana@botania.test", (await response.Content.ReadFromJsonAsync<UserProfileDto>())!.Email);
    }

    [Fact]
    public async Task queAlConsultarUnPerfilInexistenteRetorneNoEncontrado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Users.Setup(s => s.GetProfileAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserProfileDto?)null);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task queAlActualizarMiPerfilRetorneEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Users.Setup(s => s.UpdateProfileAsync(user, It.Is<UpdateUserProfileDto>(r => r.DisplayName == "Ana Ruiz"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfileDto { Id = user, DisplayName = "Ana Ruiz" });
        using var client = app.AuthenticatedClient(user);

        var response = await client.PutAsJsonAsync("/api/users/me", new UpdateUserProfileDto { DisplayName = "Ana Ruiz" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task queAlActualizarUnUsuarioInexistenteRetorneNoEncontrado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Users.Setup(s => s.UpdateProfileAsync(user, It.IsAny<UpdateUserProfileDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((UserProfileDto?)null);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/users/me", new UpdateUserProfileDto())).StatusCode);
    }

    [Fact]
    public async Task queAlRechazarElServicioUnCambioDePerfilRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Users.Setup(s => s.UpdateProfileAsync(user, It.IsAny<UpdateUserProfileDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("El email ya está en uso."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/users/me", new UpdateUserProfileDto())).StatusCode);
    }

    [Fact]
    public async Task queAlActualizarAvatarSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        using var client = app.Client();
        using var form = CreateImageForm("image/jpeg", [0xFF, 0xD8, 0xFF]);

        var response = await client.PutAsync("/api/users/me/avatar", form);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task queAlActualizarAvatarConFormatoInvalidoRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        using var client = app.AuthenticatedClient(user);
        using var form = CreateImageForm("application/pdf", [0x25, 0x50, 0x44, 0x46]);

        var response = await client.PutAsync("/api/users/me/avatar", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        app.Users.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlActualizarAvatarValidoLoComprimaYRetornePerfilActualizado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        const string avatarUrl = "https://res.cloudinary.com/demo/image/upload/v1/botania_fotos/avatar.jpg";

        app.ImageNormalizer
            .Setup(n => n.NormalizeAsync(It.IsAny<Stream>(), 256, 75, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream([0xFF, 0xD8, 0xFF, 0xD9]));
        app.Users
            .Setup(s => s.UpdateAvatarAsync(user, It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new UserProfileDto { Id = user, Email = "ana@botania.test", DisplayName = "Ana", AvatarUrl = avatarUrl });

        using var client = app.AuthenticatedClient(user);
        using var form = CreateImageForm("image/png", [0x89, 0x50, 0x4E, 0x47]);

        var response = await client.PutAsync("/api/users/me/avatar", form);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<UserProfileDto>();
        Assert.Equal(avatarUrl, profile?.AvatarUrl);
        app.ImageNormalizer.Verify(n => n.NormalizeAsync(It.IsAny<Stream>(), 256, 75, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static MultipartFormDataContent CreateImageForm(string contentType, byte[] bytes)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(fileContent, "photo", "avatar.png");
        return form;
    }
}
