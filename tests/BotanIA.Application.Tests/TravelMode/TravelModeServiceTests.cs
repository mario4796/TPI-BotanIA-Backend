using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Application.Locations;
using BotanIA.Application.TravelMode;
using BotanIA.Application.TravelMode.Exceptions;
using BotanIA.Application.TravelMode.Interfaces;
using BotanIA.Domain.Entities;
using Moq;
using Xunit;
using TravelModeEntity = BotanIA.Domain.Entities.TravelMode;

namespace BotanIA.Application.Tests.TravelMode;

public class TravelModeServiceTests
{
    private readonly Mock<ITravelModeRepository> _travelModeRepositoryMock = new();
    private readonly Mock<ILocationRepository> _locationRepositoryMock = new();
    private readonly TravelModeService _sut;

    public TravelModeServiceTests()
    {
        _sut = new TravelModeService(
            _travelModeRepositoryMock.Object,
            _locationRepositoryMock.Object);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-10)]
    public async Task StartAsync_WhenDaysIsZeroOrNegative_ThrowsInvalidOperationException(int days)
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.StartAsync(userId, locationId, days));

        Assert.Equal("La cantidad de días debe ser mayor a 0.", exception.Message);
    }

    [Fact]
    public async Task StartAsync_WhenLocationDoesNotBelongToUser_ThrowsInvalidOperationException()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        _locationRepositoryMock
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.StartAsync(userId, locationId, 5));

        Assert.Equal("El domicilio especificado no existe o no pertenece al usuario.", exception.Message);
    }

    [Fact]
    public async Task StartAsync_WhenActiveTravelModeAlreadyExists_ThrowsActiveTravelModeAlreadyExistsException()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var location = new Location { Id = locationId, OwnerUserId = userId, Name = "Casa" };

        _locationRepositoryMock
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);

        var activeExisting = new List<TravelModeEntity>
        {
            new()
            {
                Id = Guid.NewGuid(),
                LocationId = locationId,
                UserId = userId,
                Token = "token123",
                StartedAt = DateTimeOffset.UtcNow,
                EndsAt = DateTimeOffset.UtcNow.AddDays(3),
                RevokedAt = null
            }
        };

        _travelModeRepositoryMock
            .Setup(r => r.GetActiveByLocationAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(activeExisting);

        var exception = await Assert.ThrowsAsync<ActiveTravelModeAlreadyExistsException>(() =>
            _sut.StartAsync(userId, locationId, 5));

        Assert.Equal("Ya existe un modo viaje activo para este domicilio.", exception.Message);
    }

    [Fact]
    public async Task StartAsync_WhenValid_CreatesTravelModeAndReturnsDto()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var location = new Location { Id = locationId, OwnerUserId = userId, Name = "Casa" };

        _locationRepositoryMock
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);

        _travelModeRepositoryMock
            .Setup(r => r.GetActiveByLocationAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<TravelModeEntity>());

        TravelModeEntity? createdEntity = null;
        _travelModeRepositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<TravelModeEntity>(), It.IsAny<CancellationToken>()))
            .Callback<TravelModeEntity, CancellationToken>((entity, _) => createdEntity = entity)
            .Returns(Task.CompletedTask);

        var result = await _sut.StartAsync(userId, locationId, 7);

        Assert.NotNull(result);
        Assert.Equal(locationId, result.LocationId);
        Assert.False(string.IsNullOrWhiteSpace(result.Token));
        Assert.Contains(result.Token, result.Link);
        Assert.True(result.IsActive);
        Assert.Null(result.RevokedAt);
        Assert.True(result.EndsAt > result.StartedAt);

        _travelModeRepositoryMock.Verify(r => r.CreateAsync(It.IsAny<TravelModeEntity>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.NotNull(createdEntity);
        Assert.Equal(userId, createdEntity.UserId);
        Assert.Equal(locationId, createdEntity.LocationId);
    }

    [Fact]
    public async Task GetActiveAsync_WhenNoActiveMode_ReturnsNull()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var location = new Location { Id = locationId, OwnerUserId = userId, Name = "Casa" };

        _locationRepositoryMock
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);

        _travelModeRepositoryMock
            .Setup(r => r.GetActiveByLocationAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Empty<TravelModeEntity>());

        var result = await _sut.GetActiveAsync(userId, locationId);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetActiveAsync_WhenActiveExists_ReturnsDto()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var location = new Location { Id = locationId, OwnerUserId = userId, Name = "Casa" };
        var activeEntity = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = "securetoken123",
            StartedAt = DateTimeOffset.UtcNow.AddDays(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(2),
            RevokedAt = null
        };

        _locationRepositoryMock
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);

        _travelModeRepositoryMock
            .Setup(r => r.GetActiveByLocationAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { activeEntity });

        var result = await _sut.GetActiveAsync(userId, locationId);

        Assert.NotNull(result);
        Assert.Equal(activeEntity.Id, result.Id);
        Assert.Equal(activeEntity.Token, result.Token);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CancelAsync_WhenNotFound_ThrowsKeyNotFoundException()
    {
        var userId = Guid.NewGuid();
        var travelModeId = Guid.NewGuid();

        _travelModeRepositoryMock
            .Setup(r => r.GetByIdAsync(travelModeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((TravelModeEntity?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _sut.CancelAsync(userId, travelModeId));
    }

    [Fact]
    public async Task CancelAsync_WhenNotBelongingToUser_ThrowsUnauthorizedAccessException()
    {
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var travelModeId = Guid.NewGuid();

        var entity = new TravelModeEntity
        {
            Id = travelModeId,
            UserId = otherUserId,
            LocationId = Guid.NewGuid(),
            Token = "tok",
            StartedAt = DateTimeOffset.UtcNow,
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        _travelModeRepositoryMock
            .Setup(r => r.GetByIdAsync(travelModeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            _sut.CancelAsync(userId, travelModeId));
    }

    [Fact]
    public async Task CancelAsync_WhenBelongsToUser_CallsRevokeAsync()
    {
        var userId = Guid.NewGuid();
        var travelModeId = Guid.NewGuid();

        var entity = new TravelModeEntity
        {
            Id = travelModeId,
            UserId = userId,
            LocationId = Guid.NewGuid(),
            Token = "tok",
            StartedAt = DateTimeOffset.UtcNow,
            EndsAt = DateTimeOffset.UtcNow.AddDays(5),
            RevokedAt = null
        };

        _travelModeRepositoryMock
            .Setup(r => r.GetByIdAsync(travelModeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        _travelModeRepositoryMock
            .Setup(r => r.RevokeAsync(travelModeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        await _sut.CancelAsync(userId, travelModeId);

        _travelModeRepositoryMock.Verify(r => r.RevokeAsync(travelModeId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ValidateTokenAsync_WhenTokenNotFound_ThrowsKeyNotFoundException()
    {
        var token = "inexistent-token";

        _travelModeRepositoryMock
            .Setup(r => r.GetByTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync((TravelModeEntity?)null);

        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            _sut.ValidateTokenAsync(token));

        Assert.Equal("El modo viaje especificado no existe.", ex.Message);
    }

    [Fact]
    public async Task ValidateTokenAsync_WhenRevoked_ThrowsInvalidOperationException()
    {
        var token = "revoked-token";
        var entity = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            LocationId = Guid.NewGuid(),
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddDays(-2),
            EndsAt = DateTimeOffset.UtcNow.AddDays(2),
            RevokedAt = DateTimeOffset.UtcNow.AddHours(-1)
        };

        _travelModeRepositoryMock
            .Setup(r => r.GetByTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.ValidateTokenAsync(token));

        Assert.Equal("El acceso al modo viaje ha sido revocado.", ex.Message);
    }

    [Fact]
    public async Task ValidateTokenAsync_WhenExpired_ThrowsInvalidOperationException()
    {
        var token = "expired-token";
        var entity = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            LocationId = Guid.NewGuid(),
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddDays(-5),
            EndsAt = DateTimeOffset.UtcNow.AddDays(-1),
            RevokedAt = null
        };

        _travelModeRepositoryMock
            .Setup(r => r.GetByTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _sut.ValidateTokenAsync(token));

        Assert.Equal("El modo viaje ha vencido o todavía no está activo.", ex.Message);
    }

    [Fact]
    public async Task ValidateTokenAsync_WhenValid_ReturnsTravelMode()
    {
        var token = "valid-token";
        var entity = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            LocationId = Guid.NewGuid(),
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddDays(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(3),
            RevokedAt = null
        };

        _travelModeRepositoryMock
            .Setup(r => r.GetByTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entity);

        var result = await _sut.ValidateTokenAsync(token);

        Assert.NotNull(result);
        Assert.Equal(entity.Id, result.Id);
        Assert.Equal(entity.Token, result.Token);
    }
}
