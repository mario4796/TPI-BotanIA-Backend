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

        _context.PlantTasks.AddRange(taskDentroDeRango, taskFueraDeRango);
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

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }
}