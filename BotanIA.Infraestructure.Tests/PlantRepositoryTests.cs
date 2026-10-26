using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Repositories.Plants;
using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;
using PlantTask = BotanIA.Domain.Entities.PlantTask;

public class PlantRepositoryTests : IDisposable
{
    private readonly BotanIADbContext _context;
    private readonly PlantRepository _repository;

    public PlantRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new BotanIADbContext(options);
        _repository = new PlantRepository(_context);
    }

    [Fact]
    public async Task Given_TareasEnDiferentesFechas_When_GetSeedSheetByIdAsync_Then_RetornaSoloTareasDeLosProximos7Dias()
    {
        // Given
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Tomate Test",
            LifecycleStage = "seed",
            CreatedAt = DateTimeOffset.UtcNow
        };
        _context.Plants.Add(plant);

        var taskDentroDeRango = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            Title = "Revisar humedad",
            ActionType = "water",
            Status = "pending",
            DueAt = DateTimeOffset.UtcNow.AddDays(2),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        var taskFueraDeRango = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            Title = "Fertilizar",
            ActionType = "fertilize",
            Status = "pending",
            DueAt = DateTimeOffset.UtcNow.AddDays(15),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        var tareaClimatica = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            Title = "Resguardar por lluvia",
            ActionType = "climate",
            Status = "pending",
            DueAt = DateTimeOffset.UtcNow.AddDays(1),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _context.PlantTasks.AddRange(taskDentroDeRango, taskFueraDeRango, tareaClimatica);
        await _context.SaveChangesAsync();

        // When
        var sheet = await _repository.GetSeedSheetByIdAsync(plantId, userId);

        // Then
        Assert.NotNull(sheet);
        Assert.Equal(plantId, sheet.Id);
        Assert.NotNull(sheet.Calendario);
        Assert.Single(sheet.Calendario);
        Assert.Equal("Revisar humedad", sheet.Calendario[0].Tarea);
    }

    [Fact]
    public async Task Given_SeedlingConRiegoDiagnosticoYClima_When_GetSeedlingSheetByIdAsync_Then_SoloMuestraRiegoYHitos()
    {
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        _context.Plants.Add(new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Plantín Test",
            LifecycleStage = "seedling",
            SeedlingStartedAt = DateTimeOffset.UtcNow.AddDays(-2)
        });
        _context.PlantTasks.AddRange(
            new PlantTask
            {
                PlantId = plantId,
                Title = "Revisar humedad",
                ActionType = "water",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddDays(1)
            },
            new PlantTask
            {
                PlantId = plantId,
                Title = "Rehacer diagnóstico",
                ActionType = "diagnosis",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddDays(2)
            });
        _context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "Pronóstico de lluvia",
            Body = "Resguardá la planta",
            Kind = "plant",
            TargetId = plantId,
            Icon = "cloud",
            SourceType = "weather",
            SourceId = Guid.NewGuid(),
            ExpectedAt = DateTimeOffset.UtcNow.AddDays(3),
            CreatedAt = DateTimeOffset.UtcNow
        });
        await _context.SaveChangesAsync();

        var sheet = await _repository.GetSeedlingSheetByIdAsync(plantId, userId);

        Assert.NotNull(sheet);
        Assert.Equal(
            ["water", "climate"],
            sheet.Calendario.Select(task => task.ActionType).ToArray());
        Assert.NotNull(sheet.DesarrolloSeedling);
        Assert.Equal(13, sheet.DesarrolloSeedling.DaysUntilAcclimationComplete);
    }

    [Fact]
    public async Task Given_PlantaConRiegoDiagnosticoYClima_When_GetPlantSheetByIdAsync_Then_SoloMuestraRiegoYDiagnostico()
    {
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        _context.Plants.Add(new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Planta Test",
            LifecycleStage = "juvenile"
        });
        _context.PlantTasks.AddRange(
            new PlantTask
            {
                PlantId = plantId,
                Title = "Regar",
                ActionType = "water",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddDays(1)
            },
            new PlantTask
            {
                PlantId = plantId,
                Title = "Rehacer diagnóstico",
                ActionType = "diagnosis",
                Status = "pending",
                DueAt = DateTimeOffset.UtcNow.AddDays(2)
            });
        _context.Notifications.Add(new Notification
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = "Pronóstico de lluvia",
            Body = "Resguardá la planta",
            Kind = "plant",
            TargetId = plantId,
            Icon = "cloud",
            SourceType = "weather",
            SourceId = Guid.NewGuid(),
            ExpectedAt = DateTimeOffset.UtcNow.AddDays(3),
            CreatedAt = DateTimeOffset.UtcNow
        });
        await _context.SaveChangesAsync();

        var sheet = await _repository.GetPlantSheetByIdAsync(plantId, userId);

        Assert.NotNull(sheet);
        Assert.Equal(
            ["water", "diagnosis", "climate"],
            sheet.Calendario.Select(task => task.ActionType).ToArray());
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}