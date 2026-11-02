using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Repositories.Notifications;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BotanIA.Infraestructure.Tests.Notifications;

public class PushSubscriptionRepositoryTests : IDisposable
{
    private readonly BotanIADbContext _context;
    private readonly PushSubscriptionRepository _repository;

    public PushSubscriptionRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new BotanIADbContext(options);
        _repository = new PushSubscriptionRepository(_context);
    }

    [Fact]
    public async Task queAlGuardarUnaSuscripcionPermitaRecuperarlaPorSuEndpoint()
    {
        // Given
        var userId = Guid.NewGuid();
        var endpoint = "https://fcm.googleapis.com/fcm/send/device-test-123";
        var subscription = new PushSubscription
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Endpoint = endpoint,
            P256dh = "test-p256dh-key",
            Auth = "test-auth-secret",
            UserAgent = "Chrome/130.0",
            CreatedAt = DateTimeOffset.UtcNow
        };

        // When
        await _repository.AddAsync(subscription);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByEndpointAsync(endpoint);

        // Then
        Assert.NotNull(result);
        Assert.Equal(userId, result.UserId);
        Assert.Equal(endpoint, result.Endpoint);
        Assert.Equal("test-p256dh-key", result.P256dh);
    }

    [Fact]
    public async Task queAlListarSuscripcionesRetorneSoloLasDelUsuario()
    {
        // Given
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();

        var sub1 = new PushSubscription
        {
            Id = Guid.NewGuid(),
            UserId = user1,
            Endpoint = "https://fcm.googleapis.com/fcm/send/user1-pc",
            P256dh = "key1",
            Auth = "auth1",
            CreatedAt = DateTimeOffset.UtcNow
        };
        var sub2 = new PushSubscription
        {
            Id = Guid.NewGuid(),
            UserId = user1,
            Endpoint = "https://fcm.googleapis.com/fcm/send/user1-phone",
            P256dh = "key2",
            Auth = "auth2",
            CreatedAt = DateTimeOffset.UtcNow
        };
        var sub3 = new PushSubscription
        {
            Id = Guid.NewGuid(),
            UserId = user2,
            Endpoint = "https://fcm.googleapis.com/fcm/send/user2-tablet",
            P256dh = "key3",
            Auth = "auth3",
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _repository.AddAsync(sub1);
        await _repository.AddAsync(sub2);
        await _repository.AddAsync(sub3);
        await _context.SaveChangesAsync();

        // When
        var user1Subscriptions = await _repository.ListByUserIdAsync(user1);

        // Then
        Assert.Equal(2, user1Subscriptions.Count);
        Assert.All(user1Subscriptions, s => Assert.Equal(user1, s.UserId));
    }

    [Fact]
    public async Task queAlEliminarUnaSuscripcionPorSuEndpointLaQuiteDelRepositorio()
    {
        // Given
        var endpoint = "https://fcm.googleapis.com/fcm/send/to-delete";
        var subscription = new PushSubscription
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Endpoint = endpoint,
            P256dh = "p256",
            Auth = "auth",
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _repository.AddAsync(subscription);
        await _context.SaveChangesAsync();

        // When
        await _repository.DeleteByEndpointAsync(endpoint);
        await _context.SaveChangesAsync();

        var result = await _repository.GetByEndpointAsync(endpoint);

        // Then
        Assert.Null(result);
    }

    public void Dispose()
    {
        _context.Dispose();
    }
}
