using BotanIA.Application.Auth;
using BotanIA.Application.Auth.DTOs;
using BotanIA.Application.Users;
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task queAlHacerLoginConEmailInexistenteRetorneNull()
    {
        var request = new LoginRequestDto { Email = "noexiste@mail.com", Password = "CualquierPassword" };
        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(repository => repository.GetByEmailAsync(
                request.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppUser?)null);

        var jwtGeneratorMock = new Mock<IJwtGenerator>(MockBehavior.Strict);

        var service = new AuthService(
            userRepositoryMock.Object,
            jwtGeneratorMock.Object
        );

        var result = await service.LoginAsync(request);

        Assert.Null(result);
        userRepositoryMock.Verify(repository => repository.GetByEmailAsync(
            request.Email,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlHacerLoginConContrasenaIncorrectaRetorneNull()
    {
        var request = new LoginRequestDto { Email = "test@botania.com", Password = "PasswordEquivocada" };
        var user = CrearUsuarioDePrueba(request.Email, "PasswordCorrecta123");

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(repository => repository.GetByEmailAsync(
                request.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var jwtGeneratorMock = new Mock<IJwtGenerator>(MockBehavior.Strict);

        var service = new AuthService(
            userRepositoryMock.Object,
            jwtGeneratorMock.Object);

        var result = await service.LoginAsync(request);

        Assert.Null(result);
        userRepositoryMock.Verify(repository => repository.GetByEmailAsync(
            request.Email,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlHacerLoginConCuentaSuspendidaLanceExcepcion()
    {
        var request = new LoginRequestDto { Email = "suspendido@botania.com", Password = "PasswordCorrecta123" };
        var user = CrearUsuarioDePrueba(request.Email, request.Password);
        user.DisabledAt = DateTimeOffset.UtcNow;

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(repository => repository.GetByEmailAsync(
                request.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var jwtGeneratorMock = new Mock<IJwtGenerator>(MockBehavior.Strict);
        var service = new AuthService(userRepositoryMock.Object, jwtGeneratorMock.Object);

        var exception = await Assert.ThrowsAsync<AccountSuspendedException>(
            () => service.LoginAsync(request));

        Assert.Equal("La cuenta está suspendida.", exception.Message);
        jwtGeneratorMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlHacerLoginConCredencialesCorrectasRetorneElTokenYUsuario()
    {
        var request = new LoginRequestDto { Email = "test@botania.com", Password = "PasswordCorrecta123" };
        var user = CrearUsuarioDePrueba(request.Email, request.Password);
        user.Role = "Admin";
        var tokenEsperado = "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.SuperTokenFalso";

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(repository => repository.GetByEmailAsync(
                request.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var jwtGeneratorMock = new Mock<IJwtGenerator>(MockBehavior.Strict);
        jwtGeneratorMock
            .Setup(generator => generator.GenerateToken(
                user.Id,
                user.Email,
                user.PlanTier,
                user.Role))
            .Returns(tokenEsperado);

        var service = new AuthService(
            userRepositoryMock.Object,
            jwtGeneratorMock.Object);

        var result = await service.LoginAsync(request);

        Assert.NotNull(result);
        Assert.Equal(tokenEsperado, result.Token);
        Assert.Equal(user.Id, result.User.Id);
        Assert.Equal(user.Email, result.User.Email);
        Assert.Equal("Admin", result.User.Role);

        userRepositoryMock.Verify(repository => repository.GetByEmailAsync(
            request.Email,
            It.IsAny<CancellationToken>()), Times.Once);
        jwtGeneratorMock.Verify(generator => generator.GenerateToken(
            user.Id,
            user.Email,
            user.PlanTier,
            user.Role), Times.Once);
    }

    [Fact]
    public async Task queAlRegistrarUnEmailYaExistenteLanceExcepcion()
    {
        var request = new RegisterRequestDto
        {
            Email = "duplicado@botania.com",
            Password = "Pass",
            DisplayName = "User"
        };

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(repository => repository.ExistsByEmailAsync(
                request.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var jwtGeneratorMock = new Mock<IJwtGenerator>(MockBehavior.Strict);

        var service = new AuthService(
            userRepositoryMock.Object,
            jwtGeneratorMock.Object);

        var exception = await Record.ExceptionAsync(    () => service.RegisterAsync(request)   );

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal("El correo electrónico ya está registrado.", exception.Message);

        userRepositoryMock.Verify(repository => repository.ExistsByEmailAsync(
            request.Email,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlRegistrarDatosNuevosGuardeElUsuarioYRetorneElToken()
    {
        var request = new RegisterRequestDto
        {
            Email = "nuevo@botania.com",
            Password = "NewPassword123",
            DisplayName = "Nuevo Usuario",
            LocationName = "Casa",
            ProvinceId = "06",
            LocalityId = "06014010000"
        };
        var tokenEsperado = "TokenGeneradoEnElRegistro";

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(repository => repository.ExistsByEmailAsync(
                request.Email,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Simulamos que los métodos de base de datos responden bien sin hacer nada
        userRepositoryMock
            .Setup(repository => repository.AddAsync(
                It.IsAny<AppUser>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        userRepositoryMock
            .Setup(repository => repository.SaveChangesAsync(
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var jwtGeneratorMock = new Mock<IJwtGenerator>(MockBehavior.Strict);
        jwtGeneratorMock
            .Setup(generator => generator.GenerateToken(
                It.IsAny<Guid>(),
                request.Email,
                "freemium",
                "user"))
            .Returns(tokenEsperado);

        var locationRepositoryMock = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepositoryMock
            .Setup(repository => repository.AddAsync(
                It.IsAny<Location>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var geographyMock = new Mock<IGeographyProvider>(MockBehavior.Strict);
        geographyMock
            .Setup(provider => provider.GetLocalityAsync(
                request.ProvinceId,
                request.LocalityId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LocalityDto(
                request.LocalityId,
                "Adrogué",
                request.ProvinceId,
                "Buenos Aires",
                -34.8005m,
                -58.3881m));

        var service = new AuthService(
            userRepositoryMock.Object,
            jwtGeneratorMock.Object,
            locationRepositoryMock.Object,
            geographyMock.Object);

        var result = await service.RegisterAsync(request);

        Assert.NotNull(result);
        Assert.Equal(tokenEsperado, result.Token);
        Assert.Equal(request.Email, result.User.Email);
        Assert.Equal(request.DisplayName, result.User.DisplayName);

        userRepositoryMock.Verify(repository => repository.ExistsByEmailAsync(
            request.Email,
            It.IsAny<CancellationToken>()), Times.Once);
        userRepositoryMock.Verify(repository => repository.AddAsync(
            It.IsAny<AppUser>(),
            It.IsAny<CancellationToken>()), Times.Once);
        userRepositoryMock.Verify(repository => repository.SaveChangesAsync(
            It.IsAny<CancellationToken>()), Times.Once);
        locationRepositoryMock.Verify(repository => repository.AddAsync(
            It.Is<Location>(location => location.Name == request.LocationName && location.IsDefault),
            It.IsAny<CancellationToken>()), Times.Once);
        jwtGeneratorMock.Verify(generator => generator.GenerateToken(
            It.IsAny<Guid>(),
            request.Email,
            "freemium",
            "user"), Times.Once);
    }

    private static AppUser CrearUsuarioDePrueba(string email, string passwordPlana) =>
        new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(passwordPlana),
            DisplayName = "Test User",
            PlanTier = "freemium",
            TimeZone = "America/Argentina/Buenos_Aires",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
}
