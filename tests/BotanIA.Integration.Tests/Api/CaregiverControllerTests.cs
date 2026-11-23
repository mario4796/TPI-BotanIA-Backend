using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Api.Controllers;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.TravelMode.DTOs;
using BotanIA.Application.TravelMode.Interfaces;
using BotanIA.Domain.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;
using TravelModeEntity = BotanIA.Domain.Entities.TravelMode;

namespace BotanIA.Integration.Tests.Api;

public class CaregiverControllerTests
{
    private readonly Mock<ITravelModeService> _travelModeServiceMock = new();
    private readonly Mock<ILocationAreaService> _locationAreaServiceMock = new();
    private readonly Mock<ILocationAreaRepository> _locationAreaRepositoryMock = new();
    private readonly Mock<IPlantCatalogQueryService> _plantCatalogQueryServiceMock = new();
    private readonly Mock<IPlantCareTaskService> _plantCareTaskServiceMock = new();
    private readonly Mock<IPlantRepository> _plantRepositoryMock = new();
    private readonly Mock<IPlantTaskRepository> _plantTaskRepositoryMock = new();
    private readonly Mock<ISeedlingLifecycleService> _seedlingLifecycleServiceMock = new();
    private readonly Mock<INotificationRepository> _notificationRepositoryMock = new();
    private readonly Mock<INotificationService> _notificationServiceMock = new();
    private readonly CaregiverController _controller;

    public CaregiverControllerTests()
    {
        _notificationRepositoryMock
            .Setup(r => r.ListByUserIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Notification>());

        _plantCareTaskServiceMock
            .Setup(s => s.GetTasksAsync(It.IsAny<Guid>(), null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PlantTaskListItemDto>());

        _controller = new CaregiverController(
            _travelModeServiceMock.Object,
            _locationAreaServiceMock.Object,
            _locationAreaRepositoryMock.Object,
            _plantCatalogQueryServiceMock.Object,
            _plantCareTaskServiceMock.Object,
            _plantRepositoryMock.Object,
            _plantTaskRepositoryMock.Object,
            _seedlingLifecycleServiceMock.Object,
            _notificationRepositoryMock.Object,
            _notificationServiceMock.Object);
    }

    [Fact]
    public async Task queAlConsultarJardinConTokenValidoRetorneOkConAmbientesPlantasYTareas()
    {
        var token = "valid-token-123";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var taskId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _locationAreaServiceMock
            .Setup(s => s.GetMineByLocationAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LocationAreaDto>
            {
                new(areaId, locationId, "Living", "interior", "alta")
            });

        _plantCatalogQueryServiceMock
            .Setup(s => s.GetCatalogAsync(userId, It.IsAny<CancellationToken>(), locationId))
            .ReturnsAsync(new List<PlantCatalogItemDto>
            {
                new(plantId, "Monstera", "Monstera deliciosa", "Living", "healthy", 45m, "2 días", "Interior", "img.jpg", "alt", "mature", locationId, areaId)
            });

        _plantCareTaskServiceMock
            .Setup(s => s.GetTasksAsync(userId, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PlantTaskListItemDto>
            {
                new(taskId, plantId, "Monstera", "water", "Regar hoy", null, "pending", DateTimeOffset.UtcNow)
            });

        _notificationRepositoryMock
            .Setup(r => r.ListByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Notification>
            {
                new()
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    TargetId = plantId,
                    SourceType = "task",
                    SourceId = taskId,
                    Title = "Regar hoy",
                    Body = "Regar hoy",
                    CreatedAt = DateTimeOffset.UtcNow
                }
            });

        var actionResult = await _controller.GetGarden(token, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var areas = Assert.IsAssignableFrom<IReadOnlyList<CaregiverAreaDto>>(okResult.Value);
        Assert.Single(areas);
        Assert.Equal("Living", areas[0].Name);
        Assert.Single(areas[0].Plants);
        Assert.Equal("Monstera", areas[0].Plants[0].Name);
        Assert.Single(areas[0].Plants[0].Tasks);
        Assert.Equal("water", areas[0].Plants[0].Tasks[0].ActionType);
    }

    [Fact]
    public async Task queAlConsultarJardinConTokenInexistenteRetorneNoEncontrado()
    {
        var token = "non-existent-token";
        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new KeyNotFoundException("El modo viaje no fue encontrado o el enlace es inválido."));

        var actionResult = await _controller.GetGarden(token, CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(notFoundResult.Value);
        Assert.Equal("El modo viaje no fue encontrado o el enlace es inválido.", problem.Detail);
    }

    [Fact]
    public async Task queAlConsultarJardinConTokenRevocadoOVencidoRetorneSolicitudIncorrecta()
    {
        var token = "revoked-token";
        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("El modo viaje fue revocado."));

        var actionResult = await _controller.GetGarden(token, CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(badRequestResult.Value);
        Assert.Equal("El modo viaje fue revocado.", problem.Detail);
    }

    [Fact]
    public async Task queAlCompletarRiegoValidoInvoqueServicioYRetorneSinContenido()
    {
        var token = "token-123";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            LocationAreaId = areaId,
            Name = "Monstera"
        };

        var area = new LocationArea
        {
            Id = areaId,
            LocationId = locationId,
            Name = "Living"
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        _locationAreaRepositoryMock
            .Setup(r => r.GetAllByLocationIdAndUserIdAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LocationArea> { area });

        _plantCareTaskServiceMock
            .Setup(s => s.RecordWateringAsync(plantId, userId, null, true, null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WateringResultDto(true, Guid.NewGuid(), "completed", DateTimeOffset.UtcNow));

        var actionResult = await _controller.CompleteCareTask(token, plantId, "water", null, null, CancellationToken.None);

        Assert.IsType<NoContentResult>(actionResult);
        _plantCareTaskServiceMock.Verify(s => s.RecordWateringAsync(plantId, userId, null, true, null, null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlCompletarCuidadoDePlantaFueraDelAmbienteDelDomicilioRetorneNoEncontrado()
    {
        var token = "token-123";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var otherAreaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        // Plant has otherAreaId not belonging to locationId
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            LocationAreaId = otherAreaId,
            Name = "Monstera"
        };

        var area = new LocationArea
        {
            Id = areaId,
            LocationId = locationId,
            Name = "Living"
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        _locationAreaRepositoryMock
            .Setup(r => r.GetAllByLocationIdAndUserIdAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LocationArea> { area });

        var actionResult = await _controller.CompleteCareTask(token, plantId, "water", null, null, CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(notFoundResult.Value);
        Assert.Equal("La planta no fue encontrada.", problem.Detail);
    }

    [Fact]
    public async Task queAlCompletarCuidadoDePlantaDeOtroUsuarioRetorneNoEncontrado()
    {
        var token = "token-123";
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = otherUserId,
            LocationId = locationId,
            LocationAreaId = areaId,
            Name = "Monstera"
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var actionResult = await _controller.CompleteCareTask(token, plantId, "water", null, null, CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(notFoundResult.Value);
        Assert.Equal("La planta no fue encontrada.", problem.Detail);
    }

    [Fact]
    public async Task queAlCompletarCuidadoDePlantaArchivadaRetorneNoEncontrado()
    {
        var token = "token-123";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            LocationAreaId = areaId,
            Name = "Monstera",
            ArchivedAt = DateTimeOffset.UtcNow
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var actionResult = await _controller.CompleteCareTask(token, plantId, "water", null, null, CancellationToken.None);

        var notFoundResult = Assert.IsType<NotFoundObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(notFoundResult.Value);
        Assert.Equal("La planta no fue encontrada.", problem.Detail);
    }

    [Fact]
    public async Task queAlCompletarCuidadoConTipoDeTareaInvalidoRetorneSolicitudIncorrecta()
    {
        var token = "token-123";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            LocationAreaId = areaId,
            Name = "Monstera"
        };

        var area = new LocationArea
        {
            Id = areaId,
            LocationId = locationId,
            Name = "Living"
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        _locationAreaRepositoryMock
            .Setup(r => r.GetAllByLocationIdAndUserIdAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LocationArea> { area });

        var actionResult = await _controller.CompleteCareTask(token, plantId, "invalid-type", null, null, CancellationToken.None);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(actionResult);
        var problem = Assert.IsType<ProblemDetails>(badRequestResult.Value);
        Assert.Contains("invalid-type", problem.Detail);
    }

    [Fact]
    public async Task queAlConfirmarHumedadDeSemillaSinAreaLlamaConfirmSeedWateringYRetornaSinContenido()
    {
        // Bug #1: semilla sin LocationAreaId debe poder ser regada por el cuidador
        var token = "token-seed";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        // Semilla sin área asignada
        var seed = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            LocationAreaId = null,
            LifecycleStage = "seed",
            Name = "Semilla de tomate"
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(seed);

        _seedlingLifecycleServiceMock
            .Setup(s => s.ConfirmSeedWateringAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var actionResult = await _controller.CompleteCareTask(token, plantId, "water", null, null, CancellationToken.None);

        Assert.IsType<NoContentResult>(actionResult);
        _seedlingLifecycleServiceMock.Verify(
            s => s.ConfirmSeedWateringAsync(plantId, userId, It.IsAny<CancellationToken>()),
            Times.Once);
        _plantCareTaskServiceMock.Verify(
            s => s.RecordWateringAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<Guid?>(), It.IsAny<bool>(), It.IsAny<decimal?>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task queGetGardenIncluyeAlertasClimaticasComoTareasDelCuidador()
    {
        // Bug #3: alertas climáticas (weather) deben aparecer como tareas en la vista del cuidador
        var token = "token-climate";
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var areaId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var notifId = Guid.NewGuid();

        var travelMode = new TravelModeEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            LocationId = locationId,
            Token = token,
            StartedAt = DateTimeOffset.UtcNow.AddHours(-1),
            EndsAt = DateTimeOffset.UtcNow.AddDays(5)
        };

        _travelModeServiceMock
            .Setup(s => s.ValidateTokenAsync(token, It.IsAny<CancellationToken>()))
            .ReturnsAsync(travelMode);

        _locationAreaServiceMock
            .Setup(s => s.GetMineByLocationAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<LocationAreaDto>
            {
                new(areaId, locationId, "Balcón", "balcony", "outdoor")
            });

        _plantCatalogQueryServiceMock
            .Setup(s => s.GetCatalogAsync(userId, It.IsAny<CancellationToken>(), locationId))
            .ReturnsAsync(new List<PlantCatalogItemDto>
            {
                new(plantId, "Tomate", "Solanum lycopersicum", "Balcón", "healthy", null, null, "Vegetales", null, "alt", "mature", locationId, areaId)
            });

        _plantCareTaskServiceMock
            .Setup(s => s.GetTasksAsync(userId, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<PlantTaskListItemDto>());

        // Notificación climática activa para la planta
        var weatherNotif = new Notification
        {
            Id = notifId,
            UserId = userId,
            TargetId = plantId,
            SourceType = "weather",
            SourceId = plantId,
            Title = "¡Está lloviendo sobre tu Tomate!",
            Body = "Se registró lluvia. Revisá el drenaje.",
            Priority = "urgent",
            Icon = "water_drop",
            CreatedAt = DateTimeOffset.UtcNow
        };

        _notificationRepositoryMock
            .Setup(r => r.ListByUserIdAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Notification> { weatherNotif });

        var actionResult = await _controller.GetGarden(token, CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(actionResult);
        var areas = Assert.IsAssignableFrom<IReadOnlyList<CaregiverAreaDto>>(okResult.Value);
        Assert.Single(areas);
        var plantDto = Assert.Single(areas[0].Plants);
        Assert.Single(plantDto.Tasks);
        Assert.Equal("climate", plantDto.Tasks[0].ActionType);
        Assert.Equal(notifId, plantDto.Tasks[0].Id);
    }
}