using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.Commands;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Notifications;

public sealed class NotificationServiceTests
{
    [Fact]
    public async Task queAlConsultarMisNotificacionesRetorneLasActivasConContextoDePlantaYRuta()
    {
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "¡Riego atrasado!",
            Body = "La planta necesita agua urgente.",
            Priority = "urgent",
            Kind = "plant",
            TargetId = plantId,
            Icon = "water_drop",
            SourceType = "task",
            SourceId = Guid.NewGuid()
        };

        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.ListByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([notification]);
        repository
            .Setup(r => r.GetPlantContextByIdsAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, PlantNotificationContext>
            {
                [plantId] = new("Monstera", "https://res.cloudinary.com/demo/image/upload/sample.jpg")
            });

        var service = new NotificationService(repository.Object, Mock.Of<IUnitOfWork>());

        var result = await service.GetMineAsync(userId);

        var dto = Assert.Single(result);
        Assert.Equal(notification.Id, dto.Id);
        Assert.Equal("urgent", dto.Priority);
        Assert.Equal("Monstera", dto.PlantName);
        Assert.Equal("https://res.cloudinary.com/demo/image/upload/sample.jpg", dto.ImageUrl);
        Assert.Equal($"/ficha/{plantId}", dto.Route);
        Assert.False(dto.IsRead);
    }

    [Fact]
    public async Task queAlResolverUnaNotificacionLaMarqueResueltaYCompleteLaTareaPendiente()
    {
        var userId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var notification = new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "Riego programado",
            Body = "Hoy te toca regar esta planta.",
            Kind = "plant",
            TargetId = Guid.NewGuid(),
            Icon = "water_drop",
            SourceType = "task",
            SourceId = taskId
        };
        var task = new PlantTask
        {
            Id = taskId,
            PlantId = notification.TargetId.Value,
            ActionType = "water",
            Title = "Confirmar humedad",
            Status = "pending"
        };

        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.GetByIdForUserAsync(notification.Id, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);

        var taskRepository = new Mock<IPlantTaskRepository>();
        taskRepository
            .Setup(r => r.GetByIdAsync(taskId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(task);

        var unitOfWork = new Mock<IUnitOfWork>();

        var service = new NotificationService(repository.Object, unitOfWork.Object, taskRepository.Object);

        var resolved = await service.ResolveAsync(notification.Id, userId);

        Assert.True(resolved);
        Assert.NotNull(notification.ResolvedAt);
        Assert.NotNull(notification.ReadAt);
        Assert.Equal("completed", task.Status);
        Assert.NotNull(task.CompletedAt);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlCrearUnaNotificacionConserveElOrigenClimaticoYLaPrioridad()
    {
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        Notification? added = null;

        var repository = new Mock<INotificationRepository>();
        repository
            .Setup(r => r.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => added = n)
            .Returns(Task.CompletedTask);

        var unitOfWork = new Mock<IUnitOfWork>();
        var service = new NotificationService(repository.Object, unitOfWork.Object);

        var dto = await service.CreateAsync(new CreateNotificationCommand(
            userId,
            "¡Está lloviendo!",
            "Entrá la planta o protejela del exceso de agua.",
            "plant",
            plantId,
            "water_drop",
            null,
            "weather",
            plantId,
            "urgent"));

        Assert.NotNull(added);
        Assert.Equal("urgent", added.Priority);
        Assert.Equal("weather", added.SourceType);
        Assert.Equal("urgent", dto.Priority);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}
