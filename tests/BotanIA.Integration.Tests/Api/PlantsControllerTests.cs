using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BotanIA.Application.Plans;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class PlantsControllerTests
{
    [Theory]
    [InlineData("archive")]
    [InlineData("unarchive")]
    public async Task queArchivarYDesarchivarUsenPatchYRequieranSesion(string action)
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        app.PlantLifecycle.Setup(s => s.ArchivePlantAsync(id, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ArchivePlantResult.Success);
        app.PlantLifecycle.Setup(s => s.UnarchivePlantAsync(id, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(UnarchivePlantResult.Success);
        var url = $"/api/plants/{id}/{action}";
        using var anonymous = app.Client();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PatchAsync(url, null)).StatusCode);
        app.PlantLifecycle.VerifyNoOtherCalls();

        using var client = app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync(url, null)).StatusCode);
        Assert.False((await client.PostAsync(url, null)).IsSuccessStatusCode);
        if (action == "archive")
            app.PlantLifecycle.Verify(s => s.ArchivePlantAsync(id, user, It.IsAny<CancellationToken>()), Times.Once);
        else
            app.PlantLifecycle.Verify(s => s.UnarchivePlantAsync(id, user, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlConsultarElCatalogoSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync("/api/plants")).StatusCode);
        app.PlantCatalog.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarElCatalogoYLosResumenesRetorneEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.PlantCatalog.Setup(s => s.GetCatalogAsync(user, It.IsAny<CancellationToken>(), null)).ReturnsAsync([]);
        app.PlantCatalog.Setup(s => s.GetMyPlantsAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/plants")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/plants/summaries")).StatusCode);
    }

    [Fact]
    public async Task queAlConsultarUnaFichaRetorneEstadoCorrectoONoEncontradoSegunElServicio()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var found = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.PlantCatalog.Setup(s => s.GetSheetByIdAsync(found, user, It.IsAny<CancellationToken>())).ReturnsAsync(new { nombre = "Tomate" });
        app.PlantCatalog.Setup(s => s.GetSheetByIdAsync(missing, user, It.IsAny<CancellationToken>())).ReturnsAsync((object?)null);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/plants/{found}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/plants/{missing}")).StatusCode);
    }

    [Fact]
    public async Task queAlConsultarUnaFichaDeSemillaOUnDetalleInexistentesRetorneNoEncontrado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        app.PlantCatalog.Setup(s => s.GetSeedSheetByIdAsync(id, user, It.IsAny<CancellationToken>())).ReturnsAsync((SeedSheetDataDto?)null);
        app.PlantCatalog.Setup(s => s.GetPlantDetailAsync(id, user, It.IsAny<CancellationToken>())).ReturnsAsync((PlantDetailDto?)null);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/plants/{id}/seed")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/plants/{id}/detail")).StatusCode);
    }

    [Fact]
    public async Task queAlCrearUnaPlantaRechaceLaFaltaDeNombreYAcepteLosDatosValidos()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        app.PlantLifecycle.Setup(s => s.CreatePlantAsync(It.Is<BotanIA.Application.Plants.Commands.CreatePlantCommand>(c => c.OwnerUserId == user && c.Name == "Mi planta"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Detail(plantId, user));
        using var client = app.AuthenticatedClient(user);

        using var empty = new MultipartFormDataContent();
        empty.Add(new StringContent(""), "Name");
        empty.Add(new StringContent(""), "CommonName");
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/plants", empty)).StatusCode);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent("Mi planta"), "Name");
        form.Add(new StringContent("Violeta"), "CommonName");
        form.Add(new StringContent("juvenile"), "LifecycleStage");
        form.Add(new StringContent("indoor"), "Environment");
        form.Add(new StringContent(Guid.NewGuid().ToString()), "LocationId");
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("/api/plants", form)).StatusCode);
    }

    [Fact]
    public async Task queAlCrearUnaSemillaRechaceLaFaltaDeUbicacionYAcepteElAltaDelServicio()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var seedId = Guid.NewGuid();
        app.Seedlings.Setup(s => s.CreateSeedAsync(It.Is<BotanIA.Application.Plants.Commands.CreateSeedCommand>(c => c.OwnerUserId == user), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Seed(seedId));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/plants/seeds", new { commonName = "Tomate", environment = "indoor", quantity = 1 })).StatusCode);
        var created = await client.PostAsJsonAsync("/api/plants/seeds", new
        {
            commonName = "Tomate",
            locationId = Guid.NewGuid(),
            locationName = "Casa",
            environment = "indoor",
            quantity = 3
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    [Fact]
    public async Task queAlRechazarElServicioElDomicilioDeUnaSemillaRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Seedlings.Setup(s => s.CreateSeedAsync(It.IsAny<BotanIA.Application.Plants.Commands.CreateSeedCommand>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("El domicilio seleccionado no existe o no pertenece al usuario."));
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsJsonAsync("/api/plants/seeds", new
        {
            commonName = "Tomate",
            locationId = Guid.NewGuid(),
            locationName = "Casa",
            environment = "indoor",
            quantity = 1
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task queAlConvertirArchivarReactivarOTrasplantarMapeeLosResultadosDelServicio()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        app.Seedlings.Setup(s => s.ConvertSeedToPlantAsync(id, user, It.IsAny<CancellationToken>())).ReturnsAsync((PlantCatalogItemDto?)null);
        app.PlantLifecycle.Setup(s => s.ArchivePlantAsync(id, user, It.IsAny<CancellationToken>())).ReturnsAsync(ArchivePlantResult.Success);
        app.PlantLifecycle.Setup(s => s.UnarchivePlantAsync(id, user, It.IsAny<CancellationToken>())).ReturnsAsync(UnarchivePlantResult.NotArchived);
        app.Seedlings.Setup(s => s.TransplantPlantAsync(id, user, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Para registrar el trasplante, primero debés marcar los tres hitos de desarrollo de la planta."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/plants/seeds/{id}/convert", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync($"/api/plants/{id}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/plants/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsync($"/api/plants/{id}/unarchive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/plants/{id}/transplant", null)).StatusCode);
    }

    [Fact]
    public async Task queAlArchivarUnaFotoRetorneSinContenidoYAlBorrarUnaInexistenteRetorneNoEncontrado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var photoId = Guid.NewGuid();
        app.PlantPhotos.Setup(s => s.ArchivePhotoAsync(plantId, photoId, user, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        app.PlantPhotos.Setup(s => s.DeletePhotoAsync(plantId, photoId, user, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync($"/api/plants/{plantId}/photos/{photoId}/archive", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/plants/{plantId}/photos/{photoId}")).StatusCode);
    }

    [Fact]
    public async Task queAlSolicitarUnDiagnosticoRechaceLaFaltaDeFotoYAcepteLaRespuestaDelServicio()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        app.ImageNormalizer.Setup(n => n.NormalizeAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        app.PlantDiagnosis.Setup(s => s.DiagnoseByPhotoComparisonAsync(id, user, It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantComparisonDiagnosisDto("healthy", 0.9m, "Sin cambios", [], [], [], DateTimeOffset.UtcNow, "original.jpg", "profile", DateTimeOffset.UtcNow, "actual.jpg"));
        using var client = app.AuthenticatedClient(user);

        using var empty = new MultipartFormDataContent();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/plants/{id}/diagnosis", empty)).StatusCode);

        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "Photo", "actual.jpg");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/plants/{id}/diagnosis", form)).StatusCode);
    }

    [Fact]
    public async Task queAlSuperarElLimiteDeEscaneosDeSaludRetorneProhibidoConDetalleDeCuota()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        app.ImageNormalizer.Setup(n => n.NormalizeAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        app.PlantDiagnosis.Setup(s => s.DiagnoseByPhotoComparisonAsync(id, user, It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlanLimitExceededException(
                PlanErrorCodes.HealthScanPlantLimitReached,
                PlanFeatures.HealthScans,
                "Límite de 4 escaneos alcanzado",
                4,
                4,
                DateTimeOffset.UtcNow.AddDays(7)));
        using var client = app.AuthenticatedClient(user);

        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent([1, 2, 3]);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(file, "Photo", "actual.jpg");

        var response = await client.PostAsync($"/api/plants/{id}/diagnosis", form);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(PlanErrorCodes.HealthScanPlantLimitReached, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task queAlReidentificarSinFotoRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        using var client = app.AuthenticatedClient(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/plants/analyze/reidentify", new MultipartFormDataContent())).StatusCode);
    }

    [Fact]
    public async Task queAlActualizarLaFotoDePerfilRechaceLaFaltaDeArchivoYLaPlantaInexistente()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var missingId = Guid.NewGuid();
        var existingId = Guid.NewGuid();
        app.ImageNormalizer.Setup(n => n.NormalizeAsync(It.IsAny<Stream>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1]));
        app.PlantPhotos.Setup(s => s.UpdateProfilePhotoAsync(missingId, user, It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        app.PlantPhotos.Setup(s => s.UpdateProfilePhotoAsync(existingId, user, It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/plants/{existingId}/photos", new MultipartFormDataContent())).StatusCode);

        using var missingForm = new MultipartFormDataContent();
        var missingFile = new ByteArrayContent([1, 2, 3]);
        missingFile.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        missingForm.Add(missingFile, "Photo", "plantula.jpg");
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/plants/{missingId}/photos", missingForm)).StatusCode);

        using var validForm = new MultipartFormDataContent();
        var validFile = new ByteArrayContent([1, 2, 3]);
        validFile.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        validForm.Add(validFile, "Photo", "planta.jpg");
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/plants/{existingId}/photos", validForm)).StatusCode);
    }

    [Fact]
    public async Task queAlDescargarUnaFotoRetorneSuDisponibilidadSegunElAlmacenamiento()
    {
        using var app = new ApiTestFactory();
        app.PhotoStorage.Setup(s => s.OpenReadAsync("tomate.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        app.PhotoStorage.Setup(s => s.OpenReadAsync("ausente.jpg", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FileNotFoundException());
        using var client = app.Client();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/plants/photos/tomate.jpg")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/plants/photos/ausente.jpg")).StatusCode);
    }

    [Fact]
    public async Task queAlCompletarUnDiagnosticoDistingaElExitoDeLaTareaInexistenteYLaOperacionInvalida()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var taskId = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.PlantCare.Setup(s => s.CompleteDiagnosisTaskAsync(plantId, taskId, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTaskDto(taskId, plantId, "diagnosis", "Revisar", null, "completed", null));
        app.PlantCare.Setup(s => s.CompleteDiagnosisTaskAsync(plantId, missing, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync((PlantTaskDto?)null);
        app.PlantCare.Setup(s => s.CompleteDiagnosisTaskAsync(missing, taskId, user, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Solo se pueden completar tareas de diagnóstico pendientes."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/plants/{plantId}/tasks/{taskId}/complete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/plants/{plantId}/tasks/{missing}/complete", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync($"/api/plants/{missing}/tasks/{taskId}/complete", null)).StatusCode);
    }

    [Fact]
    public async Task queAlRegistrarUnRiegoRetorneExitoParaLaPlantaYNoEncontradoSiNoSeConfirmaLaSemilla()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var seedId = Guid.NewGuid();
        app.PlantCare.Setup(s => s.RecordWateringAsync(plantId, user, null, true, null, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WateringResultDto(true, null, null, DateTimeOffset.UtcNow));
        app.Seedlings.Setup(s => s.ConfirmSeedWateringAsync(seedId, user, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/plants/{plantId}/watering", new { watered = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/plants/{seedId}/watering", null)).StatusCode);
    }

    [Fact]
    public async Task queAlMarcarUnHitoDistingaElExitoDeLaPlantaInexistenteYElHitoInvalido()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.Seedlings.Setup(s => s.SetSeedlingMilestoneAsync(id, user, "cotyledons", true, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        app.Seedlings.Setup(s => s.SetSeedlingMilestoneAsync(missing, user, "cotyledons", true, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        app.Seedlings.Setup(s => s.SetSeedlingMilestoneAsync(id, user, "flor", true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("El hito de desarrollo no es válido."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/plants/{id}/seedling-milestones/cotyledons", new { completed = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/plants/{missing}/seedling-milestones/cotyledons", new { completed = true })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/plants/{id}/seedling-milestones/flor", new { completed = true })).StatusCode);
    }

    private static PlantDetailDto Detail(Guid id, Guid user) =>
        new(id, user, "Mi planta", "juvenile", "indoor", null, null, null, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null, "Violeta", null, null, null, null, null, null, []);

    private static SeedSheetDataDto Seed(Guid id) =>
        new(id, "Tomate", "Sin identificar", "", "2026-01-01", "Casa", 14, false, "", 3, "indoor", null, []);
}
