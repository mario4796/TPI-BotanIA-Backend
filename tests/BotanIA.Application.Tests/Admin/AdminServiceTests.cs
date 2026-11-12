using BotanIA.Application.Admin;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class AdminServiceTests
{
    [Fact]
    public async Task queElResumenCuenteCuentasHabilitadasYDevuelvaUsuarios()
    {
        var users = new[]
        {
            CreateUser("admin@botania.test", "Admin"),
            CreateUser("user@botania.test", "user"),
            CreateUser("suspended@botania.test", "user", DateTimeOffset.UtcNow)
        };
        var repository = new Mock<IAppUserRepository>(MockBehavior.Strict);
        repository
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(users);

        var result = await new AdminService(repository.Object).GetUsersAsync();

        Assert.Equal(3, result.TotalUsers);
        Assert.Equal(2, result.EnabledUsers);
        Assert.Equal(3, result.Users.Count);
        var suspendedUser = Assert.Single(result.Users, user => user.Email == "suspended@botania.test");
        Assert.NotNull(suspendedUser.DisabledAt);
    }

    [Fact]
    public async Task queNoPermitaSuspenderLaUltimaCuentaAdminHabilitada()
    {
        var userId = Guid.NewGuid();
        var repository = new Mock<IAppUserRepository>(MockBehavior.Strict);
        repository
            .Setup(x => x.SetEnabledAsync(userId, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(AdminAccountStatusResult.CannotDisableLastAdmin);

        var result = await new AdminService(repository.Object)
            .SetUserEnabledAsync(userId, Guid.NewGuid(), false);

        Assert.Equal(AdminAccountStatusResult.CannotDisableLastAdmin, result);
        repository.Verify(x => x.SetEnabledAsync(userId, false, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queNoPermitaSuspenderLaPropiaCuenta()
    {
        var repository = new Mock<IAppUserRepository>(MockBehavior.Strict);
        var userId = Guid.NewGuid();

        var result = await new AdminService(repository.Object)
            .SetUserEnabledAsync(userId, userId, false);

        Assert.Equal(AdminAccountStatusResult.CannotDisableSelf, result);
        repository.VerifyNoOtherCalls();
    }

    private static AppUser CreateUser(string email, string role, DateTimeOffset? disabledAt = null)
        => new()
        {
            Id = Guid.NewGuid(),
            Email = email,
            PasswordHash = "not-used",
            DisplayName = email,
            Role = role,
            DisabledAt = disabledAt
        };
}
