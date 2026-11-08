using BotanIA.Application.Climate.DTOs;
using BotanIA.Application.Climate.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Xunit;
using PlantTask = BotanIA.Domain.Entities.PlantTask;

namespace BotanIA.Infraestructure.Tests;

public class NotificationWorkerTests : IDisposable
{
    private readonly string _databaseName;
    private readonly Mock<IWeatherService> _weatherMock;
    private readonly Mock<ILogger<NotificationWorker>> _loggerMock;
    private readonly TestCycleInterceptor _interceptor;
    private readonly IServiceProvider _serviceProvider;
    private readonly NotificationWorker _worker;

    public NotificationWorkerTests()
    {
        _databaseName = Guid.NewGuid().ToString();
        _weatherMock = new Mock<IWeatherService>();
        _loggerMock = new Mock<ILogger<NotificationWorker>>();
        _interceptor = new TestCycleInterceptor();

        var services = new ServiceCollection();
        services.AddDbContext<BotanIADbContext>(opt =>
        {
            opt.UseInMemoryDatabase(_databaseName);
            opt.AddInterceptors(_interceptor);
        });
        services.AddScoped(_ => _weatherMock.Object);

        _serviceProvider = services.BuildServiceProvider();
        _worker = new NotificationWorker(_serviceProvider, _loggerMock.Object);
    }

    private BotanIADbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(_databaseName)
            .Options;
        return new BotanIADbContext(options);
    }

    private async Task RunWorkerCycleAsync()
    {
        using var cts = new CancellationTokenSource();
        _interceptor.Reset();

        var workerTask = _worker.StartAsync(cts.Token);

        // Wait until the cycle saves, or until the timeout elapses
        await Task.WhenAny(_interceptor.CycleSaved.Task, Task.Delay(500));

        cts.Cancel();
        try
        {
            await workerTask;
        }
        catch (OperationCanceledException)
        {
            // Expected cancellation
        }
    }

    private static Plant CreatePlant(
        Guid? plantId = null,
        Guid? ownerUserId = null,
        Guid? locationId = null,
        string name = "Planta de Prueba",
        string? environment = "outdoor",
        string lifecycleStage = "mature",
        DateTimeOffset? archivedAt = null)
    {
        return new Plant
        {
            Id = plantId ?? Guid.NewGuid(),
            OwnerUserId = ownerUserId ?? Guid.NewGuid(),
            LocationId = locationId ?? Guid.NewGuid(),
            Name = name,
            Environment = environment,
            LifecycleStage = lifecycleStage,
            ArchivedAt = archivedAt
        };
    }

    private static WeatherDto CreateWeatherDto(
        string condition = "Clear",
        decimal temperatureCelsius = 20m,
        decimal windSpeedKmh = 0m,
        bool hasCurrent = true,
        IReadOnlyList<ForecastPeriodDto>? hourlyForecast = null)
    {
        var location = new WeatherLocationDto(
            Id: Guid.NewGuid(),
            Name: "Ubicación de prueba",
            City: "CABA",
            Province: "Buenos Aires",
            CountryCode: "AR",
            Latitude: -34.6m,
            Longitude: -58.4m,
            TimeZone: "America/Argentina/Buenos_Aires");

        CurrentWeatherDto? current = null;
        if (hasCurrent)
        {
            current = new CurrentWeatherDto(
                ObservedAt: DateTimeOffset.UtcNow,
                TemperatureCelsius: temperatureCelsius,
                FeelsLikeCelsius: temperatureCelsius,
                HumidityPercent: 50,
                PressureHpa: 1013,
                WindSpeedKmh: windSpeedKmh,
                WindDirectionDegrees: 180,
                CloudinessPercent: 0,
                VisibilityMeters: 10000,
                RainLastHourMm: condition is "Rain" or "Storm" ? 5m : 0m,
                ConditionCode: 800,
                Condition: condition,
                Description: condition,
                Icon: "01d");
        }

        return new WeatherDto(
            Location: location,
            Current: current!,
            HourlyForecast: hourlyForecast ?? Array.Empty<ForecastPeriodDto>(),
            DailyForecast: Array.Empty<DailyWeatherDto>(),
            UpdatedAt: DateTimeOffset.UtcNow,
            Source: "Mock");
    }

    private static ForecastPeriodDto CreateForecast(DateTimeOffset forecastAt) =>
        new(
            forecastAt,
            18m,
            18m,
            70,
            1013,
            10m,
            180,
            80,
            2m,
            500,
            "Rain",
            "lluvia",
            "10d");

    #region 1. Recurring tasks (GenerateRecurringTasksAsync)

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaActivaSinTareasGenereUnRiegoSegunElFallback()
    {
        // Given
        await using (var db = CreateDbContext())
        {
            var plant = CreatePlant(name: "Ficus");
            db.Plants.Add(plant);
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var plant = await db.Plants.FirstAsync();
            var tareaGenerada = await db.PlantTasks.FirstOrDefaultAsync(t => t.PlantId == plant.Id);
            Assert.NotNull(tareaGenerada);
            Assert.Equal("water", tareaGenerada.ActionType);
            Assert.Equal("pending", tareaGenerada.Status);
            Assert.Equal("Riego", tareaGenerada.Title);
            Assert.NotNull(tareaGenerada.DueAt);
            Assert.True(tareaGenerada.DueAt > DateTimeOffset.UtcNow.AddHours(41));
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnRiegoCompletadoGenereElSiguienteSegunElFallback()
    {
        // Given
        var plantId = Guid.NewGuid();
        var fechaCompletada = DateTimeOffset.UtcNow.AddHours(-10);

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, name: "Monstera"));
            db.PlantTasks.Add(new PlantTask
            {
                Id = Guid.NewGuid(),
                PlantId = plantId,
                ActionType = "water",
                Title = "Riego previo",
                Status = "completed",
                CompletedAt = fechaCompletada
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var tareas = await db.PlantTasks.Where(t => t.PlantId == plantId).ToListAsync();
            Assert.Equal(2, tareas.Count);

            var nuevaTarea = tareas.FirstOrDefault(t => t.Status == "pending");
            Assert.NotNull(nuevaTarea);
            Assert.Equal("water", nuevaTarea.ActionType);
            Assert.Equal(fechaCompletada.AddHours(42), nuevaTarea.DueAt);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerUseLaFrecuenciaBaseDeLaEspecie()
    {
            var plantId = Guid.NewGuid();
            var speciesId = Guid.NewGuid();
            var completedAt = DateTimeOffset.UtcNow.AddHours(-2);

            await using (var db = CreateDbContext())
            {
                db.Species.Add(new Species
                {
                    Id = speciesId,
                    ScientificName = "Solanum tuberosum",
                    CommonName = "Papa",
                    Category = "vegetable",
                    BaseWateringIntervalHours = 48
                });
                db.Plants.Add(new Plant
                {
                    Id = plantId,
                    SpeciesId = speciesId,
                    Name = "Papa",
                    LocationId = Guid.NewGuid(),
                    Environment = "outdoor",
                    PotType = "Tierra directa",
                    LifecycleStage = "mature"
                });
                db.PlantTasks.Add(new PlantTask
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    ActionType = "water",
                    Title = "Riego previo",
                    Status = "completed",
                    CompletedAt = completedAt
                });
                await db.SaveChangesAsync();
            }

            await RunWorkerCycleAsync();

            await using (var db = CreateDbContext())
            {
                var plant = await db.Plants.SingleAsync(p => p.Id == plantId);
                var task = await db.PlantTasks.SingleAsync(t => t.PlantId == plantId && t.Status == "pending");

                Assert.Equal(54, plant.CalculatedWateringIntervalHours);
                Assert.Equal("catalog", plant.WateringSource);
                Assert.Equal(completedAt.AddHours(54), task.DueAt);
            }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnRiegoPendienteNoDupliqueLaTarea()
    {
        // Given
        var plantId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, name: "Potus"));
            db.PlantTasks.Add(new PlantTask
            {
                Id = Guid.NewGuid(),
                PlantId = plantId,
                ActionType = "water",
                Title = "Tarea existente",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(1)
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var tareas = await db.PlantTasks.Where(t => t.PlantId == plantId).ToListAsync();
            Assert.Single(tareas);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaArchivadaNoGenereUnaTareaDeRiego()
    {
        // Given
        var plantId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, name: "Planta archivada", archivedAt: DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var tareas = await db.PlantTasks.Where(t => t.PlantId == plantId).ToListAsync();
            Assert.Empty(tareas);
        }
    }

    #endregion

    #region 2. Watering task notifications (ProcessTaskNotificationsAsync)

    [Fact]
    public async Task queAlEjecutarElWorkerConUnRiegoAtrasadoGenereUnaNotificacionUrgente()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var taskId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Pothos"));
            db.PlantTasks.Add(new PlantTask
            {
                Id = taskId,
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(-1) // Overdue
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId);
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Riego atrasado: Pothos!", notificacion.Title);
            Assert.Equal("water_drop", notificacion.Icon);
            Assert.Equal("task", notificacion.SourceType);
            Assert.Equal(taskId, notificacion.SourceId);
            Assert.Equal(plantId, notificacion.TargetId);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnRiegoPorVencerEnCincoHorasGenereUnaNotificacionNormal()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var taskId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Suculenta"));
            db.PlantTasks.Add(new PlantTask
            {
                Id = taskId,
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(3) // Due in 3 hours (<= 5)
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId);
            Assert.NotNull(notificacion);
            Assert.Equal("normal", notificacion.Priority);
            Assert.Equal("Riego para Suculenta", notificacion.Title);
            Assert.Equal("water_drop", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnRiegoQueVenceEnMasDeCincoHorasNoGenereUnaNotificacion()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Helecho"));
            db.PlantTasks.Add(new PlantTask
            {
                Id = Guid.NewGuid(),
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(10) // Due in 10 hours (> 5)
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId).ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnRiegoPendienteDeUnaPlantaArchivadaNoGenereUnaNotificacion()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Archivada", archivedAt: DateTimeOffset.UtcNow));
            db.PlantTasks.Add(new PlantTask
            {
                Id = Guid.NewGuid(),
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(-1)
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId).ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaTareaDeOtroTipoNoGenereUnaNotificacionDeRiego()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Bonsai"));
            db.PlantTasks.Add(new PlantTask
            {
                Id = Guid.NewGuid(),
                PlantId = plantId,
                ActionType = "prune", // Not a watering task
                Title = "Podar ramas secas",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(-1)
            });
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "task").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    #endregion

    #region 3. Climate risks (ProcessClimateRisksAsync)

    [Fact]
    public async Task queAlEjecutarElWorkerConLluviaSobreUnaPlantaExteriorGenereUnaAlertaUrgente()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", name: "Rosa"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Rain", temperatureCelsius: 18m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Está lloviendo sobre tu Rosa!", notificacion.Title);
            Assert.Equal("water_drop", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConLluviaPronosticadaGenereUnaNotificacionConLaHoraEsperada()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var forecastAt = DateTimeOffset.UtcNow.AddHours(5);

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(
                plantId: plantId,
                ownerUserId: userId,
                locationId: locationId,
                environment: "outdoor"));
            await db.SaveChangesAsync();
        }
        _weatherMock.Setup(weather => weather.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(hourlyForecast: [CreateForecast(forecastAt)]));

        await RunWorkerCycleAsync();

        await using (var db = CreateDbContext())
        {
            var notification = await db.Notifications.SingleAsync(
                item => item.TargetId == plantId && item.SourceType == "weather");
            Assert.Equal("Pronóstico de lluvia: Planta de Prueba", notification.Title);
            Assert.Equal(forecastAt, notification.ExpectedAt);
            Assert.Null(notification.ResolvedAt);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConPeriodosConsecutivosDeLluviaPronosticadaGenereUnSoloAviso()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var firstRainAt = DateTimeOffset.UtcNow.AddHours(5);

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(
                plantId: plantId,
                ownerUserId: userId,
                locationId: locationId,
                environment: "outdoor"));
            await db.SaveChangesAsync();
        }
        _weatherMock.Setup(weather => weather.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(hourlyForecast:
            [
                CreateForecast(firstRainAt),
                CreateForecast(firstRainAt.AddHours(3))
            ]));

        await RunWorkerCycleAsync();

        await using (var db = CreateDbContext())
        {
            var notification = await db.Notifications.SingleAsync(
                item => item.TargetId == plantId && item.SourceType == "weather");
            Assert.Equal(firstRainAt, notification.ExpectedAt);
        }
    }

    [Fact]
    public async Task queAlDesaparecerElPronosticoDeLluviaAntesDeOcurrirResuelvaLaNotificacion()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var notification = ForecastNotification(plantId, userId, DateTimeOffset.UtcNow.AddHours(2));

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId));
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        }
        _weatherMock.Setup(weather => weather.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto());

        await RunWorkerCycleAsync();

        await using (var db = CreateDbContext())
        {
            Assert.NotNull((await db.Notifications.FindAsync(notification.Id))?.ResolvedAt);
        }
    }

    [Fact]
    public async Task queAlPasarLaHoraPronosticadaSinLluviaResuelvaLaNotificacion()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var notification = ForecastNotification(plantId, userId, DateTimeOffset.UtcNow.AddMinutes(-5));

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId));
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        }
        _weatherMock.Setup(weather => weather.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto());

        await RunWorkerCycleAsync();

        await using (var db = CreateDbContext())
        {
            Assert.NotNull((await db.Notifications.FindAsync(notification.Id))?.ResolvedAt);
        }
    }

    [Fact]
    public async Task queAlPasarLaHoraPronosticadaYRegistrarseLluviaConserveLaAlertaComoOcurrida()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var notification = ForecastNotification(plantId, userId, DateTimeOffset.UtcNow.AddMinutes(-5));

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId));
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();
        }
        _weatherMock.Setup(weather => weather.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Rain"));

        await RunWorkerCycleAsync();

        await using (var db = CreateDbContext())
        {
            var actual = await db.Notifications.FindAsync(notification.Id);
            Assert.NotNull(actual);
            Assert.Null(actual.ExpectedAt);
            Assert.Null(actual.ResolvedAt);
            Assert.Equal("¡Está lloviendo sobre tu Planta de Prueba!", actual.Title);
        }
    }

    [Fact]
    public async Task queAlCambiarLaHoraPronosticadaDeLluviaCierreElAvisoAnteriorYGenereOtro()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var previousForecastAt = DateTimeOffset.UtcNow.AddHours(5);
        var nextForecastAt = DateTimeOffset.UtcNow.AddHours(8);
        var previousNotification = ForecastNotification(plantId, userId, previousForecastAt);

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId));
            db.Notifications.Add(previousNotification);
            await db.SaveChangesAsync();
        }
        _weatherMock.Setup(weather => weather.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(hourlyForecast: [CreateForecast(nextForecastAt)]));

        await RunWorkerCycleAsync();

        await using (var db = CreateDbContext())
        {
            var notifications = await db.Notifications
                .Where(item => item.TargetId == plantId && item.SourceType == "weather")
                .ToListAsync();
            Assert.Equal(2, notifications.Count);
            Assert.NotNull(notifications.Single(item => item.Id == previousNotification.Id).ResolvedAt);
            Assert.Equal(nextForecastAt, notifications.Single(item => item.ResolvedAt == null).ExpectedAt);
        }
    }

    private static Notification ForecastNotification(Guid plantId, Guid userId, DateTimeOffset expectedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "Pronóstico de lluvia",
            Body = "Lluvia prevista",
            Kind = "plant",
            TargetId = plantId,
            Icon = "cloud",
            SourceType = "weather",
            SourceId = Guid.NewGuid(),
            Priority = "normal",
            CreatedAt = DateTimeOffset.UtcNow,
            ExpectedAt = expectedAt
        };

    // Frost by lifecycle stage

    [Fact]
    public async Task queAlEjecutarElWorkerConUnPlantinEntreCeroYCuatroGradosGenereUnaAlertaUrgenteDeHelada()
    {
        // Seedling at 3 °C outdoors is vulnerable between 0 and 4 °C
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "seedling", name: "Plantín de Tomate"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 3m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Helada en curso!: Plantín de Tomate", notificacion.Title);
            Assert.Equal("ac_unit", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnPlantinCubiertoATemperaturaBajaGenereUnaAlertaUrgenteDeHelada()
    {
        // Covered seedling at 2 °C
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "covered", lifecycleStage: "seedling", name: "Plantín Albahaca"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 2m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Helada en curso!: Plantín Albahaca", notificacion.Title);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaAdultaEntreCeroYCuatroGradosNoGenereUnaAlertaDeHelada()
    {
        // Mature plant at 3 °C tolerates temperatures down to 0 °C
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "mature", name: "Lavanda Adulta"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 3m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaAdultaBajoCeroGenereUnaAlertaUrgenteDeHelada()
    {
        // Mature plant at -1 °C: frost damages tissue at or below 0 °C
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "mature", name: "Lavanda Adulta"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: -1m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Helada en curso!: Lavanda Adulta", notificacion.Title);
            Assert.Equal("ac_unit", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaSemillaBajoCeroNoGenereUnaAlertaDeHelada()
    {
        // Dormant seed at -3 °C is not alerted
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "seed", name: "Semilla de Zapallo"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: -3m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    // Wind by lifecycle stage

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaSemillaEnClimaExtremoNoConsulteElClimaNiGenereNotificaciones()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "seed", name: "Semilla Albahaca"));
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications
                .Where(n => n.UserId == userId && n.SourceType == "weather")
                .ToListAsync();
            Assert.Empty(notificaciones);
        }
        _weatherMock.Verify(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaSemillaYVientoMenorA20KmhNoGenereUnaAlertaDeViento()
    {
        // Outdoor seed with 15 km/h wind, at or below 20 km/h
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "seed", name: "Semilla Albahaca"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 20m, windSpeedKmh: 15m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnPlantinYVientoMayorA25KmhGenereUnaAlertaUrgente()
    {
        // Outdoor seedling with 30 km/h wind, above 25 km/h
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "seedling", name: "Plantín Pimiento"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 20m, windSpeedKmh: 30m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Vientos muy fuertes!: Plantín Pimiento", notificacion.Title);
            Assert.Equal("air", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnPlantinYVientoDeHasta25KmhNoGenereUnaAlertaDeViento()
    {
        // Outdoor seedling with 22 km/h wind, at or below 25 km/h
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "seedling", name: "Plantín Pimiento"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 20m, windSpeedKmh: 22m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaAdultaYVientoMayorA40KmhGenereUnaAlertaUrgente()
    {
        // Outdoor mature plant with 45 km/h wind, above 40 km/h
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "mature", name: "Palmera"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 20m, windSpeedKmh: 45m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("¡Vientos muy fuertes!: Palmera", notificacion.Title);
            Assert.Equal("air", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaAdultaYVientoDeHasta40KmhNoGenereUnaAlertaDeViento()
    {
        // Outdoor mature plant with moderate 30 km/h wind, at or below 40 km/h
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", lifecycleStage: "mature", name: "Palmera"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 20m, windSpeedKmh: 30m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    // Other climate risks

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaOlaDeCalorGenereUnaAlerta()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "covered", name: "Cactus"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(condition: "Clear", temperatureCelsius: 38m, windSpeedKmh: 0m));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificacion = await db.Notifications.FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == "weather");
            Assert.NotNull(notificacion);
            Assert.Equal("urgent", notificacion.Priority);
            Assert.Equal("Ola de Calor: Cactus", notificacion.Title);
            Assert.Equal("wb_sunny", notificacion.Icon);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaInteriorEnClimaExtremoNoGenereUnaAlertaClimatica()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "indoor", name: "Calathea"));
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        _weatherMock.Verify(w => w.GetByLocationIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaPlantaExteriorArchivadaNoConsulteElClimaNiGenereNotificaciones()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", name: "Planta archivada", archivedAt: DateTimeOffset.UtcNow));
            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        _weatherMock.Verify(w => w.GetByLocationIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerSinDatosClimaticosActualesNoGenereUnaNotificacion()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", name: "Azalea"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateWeatherDto(hasCurrent: false));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }
    }

    [Fact]
    public async Task queAlFallarElServicioClimaticoRegistreUnaAdvertenciaYContinue()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, locationId: locationId, environment: "outdoor", name: "Margarita"));
            await db.SaveChangesAsync();
        }

        _weatherMock.Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("API del clima temporalmente no disponible"));

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.SourceType == "weather").ToListAsync();
            Assert.Empty(notificaciones);
        }

        _loggerMock.Verify(
            x => x.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, t) => v.ToString()!.Contains("No se pudo obtener el clima")),
                It.IsAny<Exception>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
    }

    #endregion

    #region 4. Notification upsert (UpsertNotificationAsync)

    [Fact]
    public async Task queAlCambiarLaPrioridadDeUnaNotificacionPendienteLaActualiceSinDuplicarla()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var taskId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Geranio"));

            // An unresolved normal-priority notification already exists
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = "Riego programado",
                Body = "Hoy te toca regar esta planta.",
                Icon = "water_drop",
                Kind = "plant",
                TargetId = plantId,
                SourceType = "task",
                SourceId = taskId,
                Priority = "normal",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-3),
                ResolvedAt = null
            });

            // The task is now overdue, so the notification should become urgent
            db.PlantTasks.Add(new PlantTask
            {
                Id = taskId,
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(-1)
            });

            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "task").ToListAsync();
            Assert.Single(notificaciones);

            var actual = notificaciones.First();
            Assert.Equal("urgent", actual.Priority);
            Assert.Equal("¡Riego atrasado: Geranio!", actual.Title);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaNotificacionDeIgualPrioridadYTituloNoLaModifiqueNiDuplique()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var fechaCreacionOriginal = DateTimeOffset.UtcNow.AddHours(-2);

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Sansevieria"));

            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = "¡Riego atrasado: Sansevieria!",
                Body = "Tu Sansevieria necesita agua urgente.",
                Icon = "water_drop",
                Kind = "plant",
                TargetId = plantId,
                SourceType = "task",
                SourceId = taskId,
                Priority = "urgent",
                CreatedAt = fechaCreacionOriginal,
                ResolvedAt = null
            });

            db.PlantTasks.Add(new PlantTask
            {
                Id = taskId,
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(-2)
            });

            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var notificaciones = await db.Notifications.Where(n => n.UserId == userId && n.SourceType == "task").ToListAsync();
            Assert.Single(notificaciones);

            var actual = notificaciones.First();
            Assert.Equal(fechaCreacionOriginal, actual.CreatedAt);
        }
    }

    [Fact]
    public async Task queAlEjecutarElWorkerConUnaNotificacionResueltaNoLaSobrescribaNiReactive()
    {
        // Given
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var notifId = Guid.NewGuid();

        await using (var db = CreateDbContext())
        {
            db.Plants.Add(CreatePlant(plantId: plantId, ownerUserId: userId, name: "Pilea"));

            db.Notifications.Add(new Notification
            {
                Id = notifId,
                UserId = userId,
                Title = "Riego programado",
                Body = "Hoy te toca regar esta planta.",
                Icon = "water_drop",
                Kind = "plant",
                TargetId = plantId,
                SourceType = "task",
                SourceId = taskId,
                Priority = "normal",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-4),
                ResolvedAt = DateTimeOffset.UtcNow.AddHours(-1) // Already resolved
            });

            db.PlantTasks.Add(new PlantTask
            {
                Id = taskId,
                PlantId = plantId,
                ActionType = "water",
                Title = "Confirmar humedad",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddHours(-2)
            });

            await db.SaveChangesAsync();
        }

        // When
        await RunWorkerCycleAsync();

        // Then
        await using (var db = CreateDbContext())
        {
            var actual = await db.Notifications.FindAsync(notifId);
            Assert.NotNull(actual);
            Assert.NotNull(actual.ResolvedAt);
            Assert.Equal("normal", actual.Priority); // It was not overwritten to urgent
            Assert.Equal("Riego programado", actual.Title);
        }
    }

    #endregion

    public void Dispose()
    {
        using var db = CreateDbContext();
        db.Database.EnsureDeleted();
    }
}

internal class TestCycleInterceptor : SaveChangesInterceptor
{
    public TaskCompletionSource<bool> CycleSaved { get; private set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Reset()
    {
        CycleSaved = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        CycleSaved.TrySetResult(true);
        return base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
