using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantServiceCoverageTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Mock<IPlantRepository> _plants = new();
    private readonly Mock<IPlantReadRepository> _plantReads = new();
    private readonly Mock<ISpeciesRepository> _species = new();
    private readonly Mock<ILocationRepository> _locations = new();
    private readonly Mock<ILocationAreaRepository> _areas = new();
    private readonly Mock<IPlantPhotoRepository> _photos = new();
    private readonly Mock<IPlantPhotoStorage> _storage = new();
    private readonly Mock<IPlantTaskRepository> _tasks = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ICareEventRepository> _careEvents = new();
    private readonly Mock<INotificationRepository> _notifications = new();

    private PlantCatalogQueryService CatalogService => new(_plantReads.Object);

    private SeedlingLifecycleService SeedlingService => new(
        _plants.Object,
        _plantReads.Object,
        _species.Object,
        _locations.Object,
        _areas.Object,
        _photos.Object,
        _storage.Object,
        _tasks.Object,
        _notifications.Object,
        _unitOfWork.Object);

    private PlantCareTaskService CareTaskService => new(
        _plants.Object,
        _plantReads.Object,
        _tasks.Object,
        _careEvents.Object,
        _notifications.Object,
        _unitOfWork.Object);

    private PlantPhotoService PhotoService => new(
        _plants.Object,
        _photos.Object,
        _storage.Object,
        _unitOfWork.Object);

    [Fact]
    public async Task queAlConsultarUnCatalogoVacioParaUnaUbicacionRetorneUnaListaVacia()
    {
        var locationId = Guid.NewGuid();
        _plantReads.Setup(r => r.GetCatalogByUserIdAsync(_userId, It.IsAny<CancellationToken>(), locationId))
            .ReturnsAsync([]);

        var result = await CatalogService.GetCatalogAsync(_userId, default, locationId);

        Assert.Empty(result);
    }

    [Fact]
    public async Task queAlConsultarMisPlantasSinResumenesRetorneUnaListaVacia()
    {
        _plantReads.Setup(r => r.GetSummariesByUserIdAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        Assert.Empty(await CatalogService.GetMyPlantsAsync(_userId));
    }

    [Fact]
    public async Task queAlNoEncontrarElDetalleDeUnaPlantaRetorneNull()
    {
        var plantId = Guid.NewGuid();
        _plantReads.Setup(r => r.GetDetailByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PlantDetailDto?)null);

        Assert.Null(await CatalogService.GetPlantDetailAsync(plantId, _userId));
    }

    [Theory]
    [InlineData("seed")]
    [InlineData("seedling")]
    [InlineData("mature")]
    public async Task queAlConsultarLaFichaSeleccioneElRepositorioSegunLaEtapaDeVida(string stage)
    {
        var plantId = Guid.NewGuid();
        _plantReads.Setup(r => r.GetLifecycleStageAsync(plantId, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(stage);
        _plantReads.Setup(r => r.GetSeedSheetByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((SeedSheetDataDto?)null);
        _plantReads.Setup(r => r.GetSeedlingSheetByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((SeedlingSheetDataDto?)null);
        _plantReads.Setup(r => r.GetPlantSheetByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PlantSheetDataDto?)null);

        Assert.Null(await CatalogService.GetSheetByIdAsync(plantId, _userId));

        _plantReads.Verify(r => r.GetSeedSheetByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()),
            stage == "seed" ? Times.Once : Times.Never);
        _plantReads.Verify(r => r.GetSeedlingSheetByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()),
            stage == "seedling" ? Times.Once : Times.Never);
        _plantReads.Verify(r => r.GetPlantSheetByIdAsync(plantId, _userId, It.IsAny<CancellationToken>()),
            stage == "mature" ? Times.Once : Times.Never);
    }

    [Fact]
    public async Task queAlConsultarLaFichaSinEtapaDeVidaRetorneNull()
    {
        var plantId = Guid.NewGuid();
        _plantReads.Setup(r => r.GetLifecycleStageAsync(plantId, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        Assert.Null(await CatalogService.GetSheetByIdAsync(plantId, _userId));
        _plantReads.Verify(r => r.GetSeedSheetByIdAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCrearUnaSemillaSinUbicacionPropiaLanceExcepcion()
    {
        _locations.Setup(r => r.GetByIdAndOwnerAsync(It.IsAny<Guid>(), _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SeedlingService.CreateSeedAsync(SeedCommand(Guid.NewGuid(), null)));

        Assert.Equal("El domicilio seleccionado no existe o no pertenece al usuario.", exception.Message);
        _plants.Verify(r => r.AddAsync(It.IsAny<Plant>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCrearUnaSemillaConUnAmbienteAjenoAlDomicilioLanceExcepcion()
    {
        var location = new Location { Id = Guid.NewGuid(), OwnerUserId = _userId, Name = "Casa" };
        _locations.Setup(r => r.GetByIdAndOwnerAsync(location.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);
        _areas.Setup(r => r.GetAllByLocationIdAndUserIdAsync(location.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SeedlingService.CreateSeedAsync(SeedCommand(location.Id, Guid.NewGuid())));

        Assert.Equal("El ambiente seleccionado no pertenece al domicilio.", exception.Message);
    }

    [Fact]
    public async Task queAlCrearUnaSemillaGuardeSusDatosYRetorneLaFicha()
    {
        Plant? saved = null;
        var location = new Location { Id = Guid.NewGuid(), OwnerUserId = _userId, Name = "Casa" };
        _locations.Setup(r => r.GetByIdAndOwnerAsync(location.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);
        _species.Setup(r => r.GetByScientificNameAsync("Solanum lycopersicum", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Species?)null);
        _species.Setup(r => r.AddAsync(It.IsAny<Species>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _plants.Setup(r => r.AddAsync(It.IsAny<Plant>(), It.IsAny<CancellationToken>()))
            .Callback<Plant, CancellationToken>((plant, _) => saved = plant)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var sheet = await SeedlingService.CreateSeedAsync(SeedCommand(location.Id, null));

        Assert.NotNull(saved);
        Assert.Equal("seed", saved.LifecycleStage);
        Assert.Equal("Tomate", saved.Name);
        Assert.Equal("Tomate", sheet.Nombre);
        Assert.Equal("Solanum lycopersicum", sheet.NombreCientifico);
        Assert.Equal("Casa", sheet.Ubicacion);
        Assert.Equal(3, sheet.Cantidad);
        Assert.False(sheet.RegadaHoy);
    }

    [Fact]
    public async Task queAlConvertirUnaSemillaAjenaRetorneNullSinGuardar()
    {
        var plantId = Guid.NewGuid();
        _plants.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Plant { Id = plantId, OwnerUserId = Guid.NewGuid(), LifecycleStage = "seed" });

        Assert.Null(await SeedlingService.ConvertSeedToPlantAsync(plantId, _userId));
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlConvertirUnaSemillaLaPaseAPlantinYRegistreLaFecha()
    {
        var plant = new Plant { Id = Guid.NewGuid(), OwnerUserId = _userId, Name = "Tomate", LifecycleStage = "seed" };
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _plantReads.Setup(r => r.GetCatalogItemByIdAsync(plant.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CatalogItem(plant.Id, "seedling"));
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await SeedlingService.ConvertSeedToPlantAsync(plant.Id, _userId);

        Assert.Equal("seedling", plant.LifecycleStage);
        Assert.NotNull(plant.SeedlingStartedAt);
        Assert.Equal("seedling", result!.LifecycleStage);
    }

    [Fact]
    public async Task queAlConvertirUnaPlantaQueYaNoEsSemillaConserveLaEtapaSinGuardar()
    {
        var plant = new Plant { Id = Guid.NewGuid(), OwnerUserId = _userId, Name = "Tomate", LifecycleStage = "juvenile" };
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _plantReads.Setup(r => r.GetCatalogItemByIdAsync(plant.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CatalogItem(plant.Id, "juvenile"));

        await SeedlingService.ConvertSeedToPlantAsync(plant.Id, _userId);

        Assert.Equal("juvenile", plant.LifecycleStage);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlActualizarLaFotoDePerfilDeUnaPlantaInexistenteRetorneFalseSinAlmacenarla()
    {
        var plantId = Guid.NewGuid();
        _plants.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Plant?)null);

        var updated = await PhotoService.UpdateProfilePhotoAsync(plantId, _userId, new MemoryStream([1]), "image/jpeg");

        Assert.False(updated);
        _storage.Verify(s => s.SaveAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _photos.Verify(r => r.AddAsync(It.IsAny<PlantPhoto>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlActualizarLaFotoDePerfilDeUnaPlantaLaGuardeComoPerfilYRetorneTrue()
    {
        var plant = new Plant { Id = Guid.NewGuid(), OwnerUserId = _userId, Name = "Tomate", LifecycleStage = "seedling" };
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _storage.Setup(s => s.SaveAsync(It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync("photos/tomate.jpg");
        _photos.Setup(r => r.AddAsync(It.Is<PlantPhoto>(p => p.PlantId == plant.Id && p.Kind == "profile" && p.StorageKey == "photos/tomate.jpg"), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var updated = await PhotoService.UpdateProfilePhotoAsync(plant.Id, _userId, new MemoryStream([1]), "image/jpeg");

        Assert.True(updated);
        _photos.VerifyAll();
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlMarcarUnHitoDeUnPlantinInexistenteRetorneFalse()
    {
        _plants.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Plant?)null);

        Assert.False(await SeedlingService.SetSeedlingMilestoneAsync(Guid.NewGuid(), _userId, "cotyledons", true));
    }

    [Fact]
    public async Task queAlMarcarUnHitoDesconocidoLanceExcepcionSinGuardar()
    {
        var plant = Seedling();
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SeedlingService.SetSeedlingMilestoneAsync(plant.Id, _userId, "flor", true));

        Assert.Equal("El hito de desarrollo no es válido.", exception.Message);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlMarcarLosCotiledonesRegistreLaFecha()
    {
        var plant = Seedling();
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        Assert.True(await SeedlingService.SetSeedlingMilestoneAsync(plant.Id, _userId, "cotyledons", true));
        Assert.NotNull(plant.CotyledonsUnfoldedAt);
    }

    [Fact]
    public async Task queAlCompletarUnDiagnosticoDeOtraPlantaRetorneNull()
    {
        var plant = OwnedPlant("mature");
        var task = PendingTask(Guid.NewGuid(), "diagnosis");
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        Assert.Null(await CareTaskService.CompleteDiagnosisTaskAsync(plant.Id, task.Id, _userId));
    }

    [Fact]
    public async Task queAlCompletarComoDiagnosticoUnaTareaDeRiegoLanceExcepcion()
    {
        var plant = OwnedPlant("mature");
        var task = PendingTask(plant.Id, "water");
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CareTaskService.CompleteDiagnosisTaskAsync(plant.Id, task.Id, _userId));

        Assert.Equal("Solo se pueden completar tareas de diagnóstico pendientes.", exception.Message);
    }

    [Fact]
    public async Task queAlCompletarUnDiagnosticoDeUnPlantinLanceExcepcion()
    {
        var plant = OwnedPlant("seedling");
        var task = PendingTask(plant.Id, "diagnosis");
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CareTaskService.CompleteDiagnosisTaskAsync(plant.Id, task.Id, _userId));

        Assert.Equal("Las tareas de diagnóstico solo están disponibles para plantas.", exception.Message);
    }

    [Fact]
    public async Task queAlCompletarUnDiagnosticoMarqueLaTareaCompletadaYResuelvaLaNotificacion()
    {
        var plant = OwnedPlant("mature");
        var task = PendingTask(plant.Id, "diagnosis");
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetByIdAsync(task.Id, It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _notifications.Setup(r => r.ResolveTaskNotificationAsync(task.Id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await CareTaskService.CompleteDiagnosisTaskAsync(plant.Id, task.Id, _userId);

        Assert.Equal("completed", task.Status);
        Assert.Equal("completed", result!.Status);
        _notifications.VerifyAll();
    }

    [Fact]
    public async Task queAlRegistrarElRiegoDeUnaPlantaArchivadaRetorneNull()
    {
        var plant = OwnedPlant("mature");
        plant.ArchivedAt = DateTimeOffset.UtcNow;
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);

        Assert.Null(await CareTaskService.RecordWateringAsync(plant.Id, _userId, null, true, null, null, null));
    }

    [Fact]
    public async Task queAlRegistrarUnRiegoConTareaInexistenteLanceExcepcion()
    {
        var plant = OwnedPlant("mature");
        var taskId = Guid.NewGuid();
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetByIdAsync(taskId, It.IsAny<CancellationToken>())).ReturnsAsync((PlantTask?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CareTaskService.RecordWateringAsync(plant.Id, _userId, taskId, true, null, null, null));

        Assert.Equal("La tarea de riego no existe.", exception.Message);
    }

    [Fact]
    public async Task queAlRegistrarUnRiegoConCantidadSinUnidadLanceExcepcion()
    {
        var plant = OwnedPlant("mature");
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetNextPendingAsync(plant.Id, "water", It.IsAny<CancellationToken>()))
            .ReturnsAsync((PlantTask?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CareTaskService.RecordWateringAsync(plant.Id, _userId, null, true, 250m, null, null));

        Assert.Equal("La cantidad y la unidad deben informarse juntas.", exception.Message);
    }

    [Fact]
    public async Task queAlRegistrarUnRiegoGuardeElCuidadoYCompleteLaTareaPendiente()
    {
        var plant = OwnedPlant("mature");
        var task = PendingTask(plant.Id, "water");
        CareEvent? saved = null;
        _plants.Setup(r => r.GetByIdAsync(plant.Id, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        _tasks.Setup(r => r.GetNextPendingAsync(plant.Id, "water", It.IsAny<CancellationToken>())).ReturnsAsync(task);
        _careEvents.Setup(r => r.AddAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()))
            .Callback<CareEvent, CancellationToken>((careEvent, _) => saved = careEvent)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _notifications.Setup(r => r.ResolveTaskNotificationAsync(task.Id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await CareTaskService.RecordWateringAsync(plant.Id, _userId, null, true, 250m, "ml", "maceta");

        Assert.NotNull(saved);
        Assert.Equal("watering", saved.CareType);
        Assert.Equal(250m, saved.Amount);
        Assert.Equal("ml", saved.Unit);
        Assert.Equal("completed", task.Status);
        Assert.True(result!.Watered);
        Assert.Equal(task.Id, result.TaskId);
    }

    [Fact]
    public async Task queAlConsultarTareasPorMasDe31DiasLanceExcepcion()
    {
        var from = DateTimeOffset.UtcNow;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CareTaskService.GetTasksAsync(_userId, from, from.AddDays(32)));

        Assert.Equal("El período consultado no puede superar los 31 días.", exception.Message);
    }

    [Fact]
    public async Task queAlConsultarTareasUseElUsuarioYLasFechasIndicadas()
    {
        var from = DateTimeOffset.UtcNow;
        var to = from.AddDays(7);
        _plantReads.Setup(r => r.GetTasksByUserIdAsync(_userId, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        Assert.Empty(await CareTaskService.GetTasksAsync(_userId, from, to));
        _plantReads.VerifyAll();
    }

    private CreateSeedCommand SeedCommand(Guid locationId, Guid? areaId) =>
        new(_userId, "Tomate", "Solanum lycopersicum", locationId, areaId, "Casa", "outdoor", "Maceta", null, null, 3);

    private Plant OwnedPlant(string stage) => new()
    {
        Id = Guid.NewGuid(),
        OwnerUserId = _userId,
        Name = "Tomate",
        LifecycleStage = stage
    };

    private Plant Seedling() => OwnedPlant("seedling");

    private static PlantTask PendingTask(Guid plantId, string actionType) => new()
    {
        Id = Guid.NewGuid(),
        PlantId = plantId,
        ActionType = actionType,
        Title = "Tarea",
        Status = "pending"
    };

    private static PlantCatalogItemDto CatalogItem(Guid id, string stage) =>
        new(id, "Tomate", "Solanum lycopersicum", "Casa", "ok", null, "", "huerta", "", "Tomate", stage);
}
