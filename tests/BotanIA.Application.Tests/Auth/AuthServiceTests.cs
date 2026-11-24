using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Auth;
using BotanIA.Application.Auth.DTOs;
using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Users;
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Options;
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

    [Fact]
    public async Task queAlSolicitarRecuperacionConEmailInexistenteNoEnvieNiFalle()
    {
        var users = new Mock<IAppUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("noexiste@botania.app", It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppUser?)null);

        var tokens = new Mock<IPasswordResetTokenRepository>(MockBehavior.Strict);
        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);

        var service = BuildRecoveryAuthService(users.Object, tokens.Object, emailSender.Object);

        await service.RecoverPasswordAsync("noexiste@botania.app");

        tokens.VerifyNoOtherCalls();
        emailSender.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlSolicitarRecuperacionGuardeHashYEnvieLinkHttps()
    {
        var now = new DateTimeOffset(2026, 11, 22, 18, 0, 0, TimeSpan.Zero);
        var user = CrearUsuarioDePrueba("ana@botania.app", "BotanIA#987!Segura");
        PasswordResetToken? storedToken = null;
        EmailMessage? sentEmail = null;

        var users = new Mock<IAppUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("ana@botania.app", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        users.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var tokens = new Mock<IPasswordResetTokenRepository>(MockBehavior.Strict);
        tokens.Setup(r => r.CountRecentForUserAsync(user.Id, now.AddMinutes(-15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        tokens.Setup(r => r.InvalidateActiveForUserAsync(user.Id, now, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        tokens.Setup(r => r.AddAsync(It.IsAny<PasswordResetToken>(), It.IsAny<CancellationToken>()))
            .Callback<PasswordResetToken, CancellationToken>((t, _) => storedToken = t)
            .Returns(Task.CompletedTask);

        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);
        emailSender.Setup(s => s.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()))
            .Callback<EmailMessage, CancellationToken>((m, _) => sentEmail = m)
            .ReturnsAsync(new EmailSendResult(EmailSendOutcome.Sent, "re_ok"));

        var service = BuildRecoveryAuthService(users.Object, tokens.Object, emailSender.Object, now);
        await service.RecoverPasswordAsync("ana@botania.app");

        Assert.NotNull(storedToken);
        Assert.NotNull(sentEmail);
        Assert.Equal("ana@botania.app", sentEmail!.ToEmail);
        Assert.Contains("https://botania.app/restablecer-contrase%C3%B1a?token=", sentEmail.TextBody);
        Assert.DoesNotContain(storedToken!.TokenHash, sentEmail.TextBody);
        Assert.Equal(now.AddMinutes(30), storedToken.ExpiresAt);
    }

    [Fact]
    public async Task queAlSuperarLimiteAntiSpamDeRecuperacionNoGenereNuevoToken()
    {
        var now = new DateTimeOffset(2026, 11, 22, 18, 0, 0, TimeSpan.Zero);
        var user = CrearUsuarioDePrueba("ana@botania.app", "BotanIA#987!Segura");

        var users = new Mock<IAppUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByEmailAsync("ana@botania.app", It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var tokens = new Mock<IPasswordResetTokenRepository>(MockBehavior.Strict);
        tokens.Setup(r => r.CountRecentForUserAsync(user.Id, now.AddMinutes(-15), It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);

        var emailSender = new Mock<IEmailSender>(MockBehavior.Strict);
        var service = BuildRecoveryAuthService(users.Object, tokens.Object, emailSender.Object, now);

        await service.RecoverPasswordAsync("ana@botania.app");

        emailSender.VerifyNoOtherCalls();
        tokens.Verify(r => r.AddAsync(It.IsAny<PasswordResetToken>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlRestablecerConTokenValidoActualiceElHashYMarqueElTokenComoUsado()
    {
        var now = new DateTimeOffset(2026, 11, 22, 18, 10, 0, TimeSpan.Zero);
        var user = CrearUsuarioDePrueba("ana@botania.app", "ViejaClave#987!Segura");
        const string rawToken = "token-plano-secreto";
        var tokenHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        var tokenEntity = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = tokenHash,
            CreatedAt = now.AddMinutes(-10),
            ExpiresAt = now.AddMinutes(20)
        };

        var users = new Mock<IAppUserRepository>(MockBehavior.Strict);
        users.Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        users.Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var tokens = new Mock<IPasswordResetTokenRepository>(MockBehavior.Strict);
        tokens.Setup(r => r.GetByTokenHashAsync(tokenHash, It.IsAny<CancellationToken>()))
            .ReturnsAsync(tokenEntity);
        tokens.Setup(r => r.InvalidateActiveForUserAsync(user.Id, now, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = BuildRecoveryAuthService(users.Object, tokens.Object, Mock.Of<IEmailSender>(), now);
        var ok = await service.ResetPasswordAsync(new ResetPasswordRequestDto
        {
            Token = rawToken,
            NewPassword = "NuevaClave#742!Segura",
            ConfirmPassword = "NuevaClave#742!Segura"
        });

        Assert.True(ok);
        Assert.Equal(now, tokenEntity.UsedAt);
        Assert.True(BCrypt.Net.BCrypt.Verify("NuevaClave#742!Segura", user.PasswordHash));
        users.Verify(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlRestablecerConTokenExpiradoOUsadoRetorneFalse()
    {
        var now = new DateTimeOffset(2026, 11, 22, 18, 45, 0, TimeSpan.Zero);
        const string rawToken = "token-expirado";
        var tokenHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
        var expiredToken = new PasswordResetToken
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            TokenHash = tokenHash,
            CreatedAt = now.AddMinutes(-40),
            ExpiresAt = now.AddMinutes(-10)
        };

        var tokens = new Mock<IPasswordResetTokenRepository>(MockBehavior.Strict);
        tokens.Setup(r => r.GetByTokenHashAsync(tokenHash, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expiredToken);

        var users = new Mock<IAppUserRepository>(MockBehavior.Strict);
        var service = BuildRecoveryAuthService(users.Object, tokens.Object, Mock.Of<IEmailSender>(), now);

        var ok = await service.ResetPasswordAsync(new ResetPasswordRequestDto
        {
            Token = rawToken,
            NewPassword = "NuevaClave#742!Segura",
            ConfirmPassword = "NuevaClave#742!Segura"
        });

        Assert.False(ok);
        users.VerifyNoOtherCalls();
    }

    private static AuthService BuildRecoveryAuthService(
        IAppUserRepository users,
        IPasswordResetTokenRepository tokens,
        IEmailSender emailSender,
        DateTimeOffset? now = null) =>
        new(
            users,
            Mock.Of<IJwtGenerator>(),
            passwordResetTokens: tokens,
            emailSender: emailSender,
            emailOptions: Options.Create(new EmailOptions
            {
                Enabled = true,
                BaseUrl = "https://api.resend.com",
                ApiKey = "re_test",
                FromAddress = "alertas@botania.app",
                FrontendBaseUrl = "https://botania.app",
                RequireHttpsLinks = true
            }),
            clock: new FixedClock(now ?? DateTimeOffset.UtcNow));

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
