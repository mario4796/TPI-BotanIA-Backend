using BotanIA.Application.Locations;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Users;
using BotanIA.Application.Users.DTOs;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Users;

public sealed class UserServiceTests
{
    [Fact]
    public async Task queAlConsultarElPerfilDeUnUsuarioInexistenteRetorneNull()
    {
        var userId = Guid.NewGuid();
        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AppUser?)null);

        var service = new UserService(userRepositoryMock.Object);

        var result = await service.GetProfileAsync(userId);

        Assert.Null(result);
    }

    [Fact]
    public async Task queAlConsultarElPerfilRetorneElNombreSeparadoYLaUbicacionPredeterminada()
    {
        var userId = Guid.NewGuid();
        var user = new AppUser
        {
            Id = userId,
            Email = "fede@botania.com",
            PasswordHash = "hash",
            DisplayName = "Federico Hodara",
            Phone = "+54 11 1234 5678",
            BirthDate = new DateOnly(1999, 5, 10),
            TemperatureUnit = "celsius",
            PlanTier = "freemium",
            TimeZone = "America/Argentina/Buenos_Aires",
            TelegramChatId = 123456789L
        };

        var location = new Location
        {
            Id = Guid.NewGuid(),
            OwnerUserId = userId,
            Name = "Depto",
            ProvinceGeorefId = "02",
            Province = "Ciudad Autónoma de Buenos Aires",
            LocalityGeorefId = "0204201001",
            City = "Caballito",
            Latitude = -34.616m,
            Longitude = -58.440m,
            IsDefault = true
        };

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);

        var locationRepositoryMock = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepositoryMock
            .Setup(r => r.ListByOwnerAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([location]);

        var service = new UserService(userRepositoryMock.Object, locationRepositoryMock.Object);

        var result = await service.GetProfileAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(userId, result.Id);
        Assert.Equal("fede@botania.com", result.Email);
        Assert.Equal("Federico Hodara", result.DisplayName);
        Assert.Equal("Federico", result.FirstName);
        Assert.Equal("Hodara", result.LastName);
        Assert.Equal("+54 11 1234 5678", result.Phone);
        Assert.Equal(new DateOnly(1999, 5, 10), result.BirthDate);
        Assert.Equal("celsius", result.TemperatureUnit);
        Assert.True(result.TelegramLinked);
        Assert.Equal("Depto", result.LocationName);
        Assert.Equal("Caballito", result.City);
        Assert.Equal("Ciudad Autónoma de Buenos Aires", result.Province);
    }

    [Fact]
    public async Task queAlActualizarUnPerfilValidoActualiceElUsuarioYLaUbicacionPredeterminada()
    {
        var userId = Guid.NewGuid();
        var user = new AppUser
        {
            Id = userId,
            Email = "fede@botania.com",
            PasswordHash = "hash",
            DisplayName = "Federico Hodara",
            TemperatureUnit = "celsius"
        };

        var location = new Location
        {
            Id = Guid.NewGuid(),
            OwnerUserId = userId,
            Name = "Casa",
            ProvinceGeorefId = "02",
            Province = "Ciudad Autónoma de Buenos Aires",
            LocalityGeorefId = "0204201001",
            City = "Caballito",
            IsDefault = true
        };

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        userRepositoryMock
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var locationRepositoryMock = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepositoryMock
            .Setup(r => r.ListByOwnerAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([location]);

        var service = new UserService(userRepositoryMock.Object, locationRepositoryMock.Object);

        var updated = await service.UpdateProfileAsync(userId, new UpdateUserProfileDto
        {
            FirstName = "Fede",
            LastName = "Hodara",
            Email = "fede@botania.com",
            Phone = "+54 11 9999 0000",
            BirthDate = new DateOnly(2000, 1, 20),
            TemperatureUnit = "Fahrenheit (°F)",
            LocationName = "Mi Hogar"
        });

        Assert.NotNull(updated);
        Assert.Equal("Fede Hodara", updated.DisplayName);
        Assert.Equal("Fede", updated.FirstName);
        Assert.Equal("Hodara", updated.LastName);
        Assert.Equal("+54 11 9999 0000", updated.Phone);
        Assert.Equal(new DateOnly(2000, 1, 20), updated.BirthDate);
        Assert.Equal("fahrenheit", updated.TemperatureUnit);
        Assert.Equal("Mi Hogar", updated.LocationName);
        Assert.Equal("Mi Hogar", location.Name);
    }

    [Fact]
    public async Task queAlActualizarElAvatarGuardeLaNuevaFotoYElimineLaAnterior()
    {
        var userId = Guid.NewGuid();
        const string oldAvatarUrl = "https://res.cloudinary.com/demo/image/upload/v1/botania_fotos/old.jpg";
        const string newAvatarUrl = "https://res.cloudinary.com/demo/image/upload/v2/botania_fotos/new.jpg";
        var user = new AppUser
        {
            Id = userId,
            Email = "fede@botania.com",
            PasswordHash = "hash",
            DisplayName = "Federico Hodara",
            AvatarUrl = oldAvatarUrl
        };

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        userRepositoryMock
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var photoStorageMock = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorageMock
            .Setup(s => s.SaveAsync(It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(newAvatarUrl);
        photoStorageMock
            .Setup(s => s.DeleteAsync(oldAvatarUrl, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new UserService(userRepositoryMock.Object, photoStorage: photoStorageMock.Object);
        using var photoStream = new MemoryStream([1, 2, 3]);

        var updated = await service.UpdateAvatarAsync(userId, photoStream, "image/jpeg");

        Assert.NotNull(updated);
        Assert.Equal(newAvatarUrl, updated.AvatarUrl);
        Assert.Equal(newAvatarUrl, user.AvatarUrl);
        photoStorageMock.Verify(s => s.DeleteAsync(oldAvatarUrl, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queSiFallaElGuardadoDelAvatarEnBaseDeDatosSeElimineLaFotoRecienSubida()
    {
        var userId = Guid.NewGuid();
        const string newAvatarUrl = "https://res.cloudinary.com/demo/image/upload/v2/botania_fotos/new.jpg";
        var user = new AppUser
        {
            Id = userId,
            Email = "fede@botania.com",
            PasswordHash = "hash",
            DisplayName = "Federico Hodara"
        };

        var userRepositoryMock = new Mock<IAppUserRepository>(MockBehavior.Strict);
        userRepositoryMock
            .Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        userRepositoryMock
            .Setup(r => r.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("DB error"));

        var photoStorageMock = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorageMock
            .Setup(s => s.SaveAsync(It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(newAvatarUrl);
        photoStorageMock
            .Setup(s => s.DeleteAsync(newAvatarUrl, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new UserService(userRepositoryMock.Object, photoStorage: photoStorageMock.Object);
        using var photoStream = new MemoryStream([1, 2, 3]);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateAvatarAsync(userId, photoStream, "image/jpeg"));

        photoStorageMock.Verify(s => s.DeleteAsync(newAvatarUrl, It.IsAny<CancellationToken>()), Times.Once);
    }
}
