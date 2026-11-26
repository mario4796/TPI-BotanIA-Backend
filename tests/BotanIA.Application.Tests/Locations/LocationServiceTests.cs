using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Locations;

public sealed class LocationServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Mock<ILocationRepository> _locations = new();
    private readonly Mock<IGeographyProvider> _geography = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();

    private LocationService Service => new(_locations.Object, _geography.Object, _unitOfWork.Object);

    [Fact]
    public async Task queAlConsultarMisUbicacionesMapeeLosDatosDelRepositorio()
    {
        var location = OwnedLocation("Casa");
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([location]);

        var result = await Service.GetMineAsync(_userId);

        var dto = Assert.Single(result);
        Assert.Equal(location.Id, dto.Id);
        Assert.Equal("Casa", dto.Name);
        Assert.Equal("Palermo", dto.City);
        Assert.True(dto.IsDefault);
    }

    [Fact]
    public async Task queAlNoEncontrarUnaUbicacionPropiaRetorneNull()
    {
        _locations.Setup(r => r.GetByIdAndOwnerAsync(It.IsAny<Guid>(), _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);

        var result = await Service.GetOwnedAsync(Guid.NewGuid(), _userId);

        Assert.Null(result);
    }

    [Fact]
    public async Task queAlCrearUnaUbicacionSinNombreLanceExcepcionSinGuardar()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service.CreateAsync(_userId, new CreateLocationRequest("   ", "06", "1")));

        Assert.Equal("Ingresá un nombre para el domicilio.", exception.Message);
        _locations.Verify(r => r.AddAsync(It.IsAny<Location>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCrearUnaUbicacionConNombreRepetidoLaRechaceSinConsultarGeografia()
    {
        _locations.Setup(r => r.GetByOwnerAndNameAsync(_userId, "Casa", It.IsAny<CancellationToken>()))
            .ReturnsAsync(OwnedLocation("Casa"));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service.CreateAsync(_userId, new CreateLocationRequest(" Casa ", "06", "1")));

        Assert.Equal("Ya existe un domicilio activo con ese nombre.", exception.Message);
        _geography.Verify(g => g.GetLocalityAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCrearUnaUbicacionConLocalidadDeOtraProvinciaLanceExcepcion()
    {
        _locations.Setup(r => r.GetByOwnerAndNameAsync(_userId, "Casa", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        _geography.Setup(g => g.GetLocalityAsync("06", "999", It.IsAny<CancellationToken>()))
            .ReturnsAsync((LocalityDto?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service.CreateAsync(_userId, new CreateLocationRequest("Casa", "06", "999")));

        Assert.Equal("La localidad seleccionada no pertenece a la provincia indicada.", exception.Message);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCrearLaPrimeraUbicacionLaMarqueComoPredeterminada()
    {
        Location? saved = null;
        SetupValidCreate();
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        _locations.Setup(r => r.AddAsync(It.IsAny<Location>(), It.IsAny<CancellationToken>()))
            .Callback<Location, CancellationToken>((location, _) => saved = location)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await Service.CreateAsync(_userId, new CreateLocationRequest("Casa", "02", "1", false));

        Assert.NotNull(saved);
        Assert.True(saved.IsDefault);
        Assert.True(result.IsDefault);
        Assert.Equal("Palermo", result.City);
    }

    [Fact]
    public async Task queAlSuperarElLimiteDeDomiciliosLancePlanLimitExceededSinConsultarGeografia()
    {
        var entitlements = new Mock<IPlanEntitlementService>();
        entitlements
            .Setup(e => e.EnsureCanCreateLocationAsync(_userId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlanLimitExceededException(
                PlanErrorCodes.LocationLimitReached,
                PlanFeatures.MultipleLocations,
                "Solo 1 domicilio gratis",
                1,
                1));
        var service = new LocationService(_locations.Object, _geography.Object, _unitOfWork.Object, entitlements.Object);

        await Assert.ThrowsAsync<PlanLimitExceededException>(() =>
            service.CreateAsync(_userId, new CreateLocationRequest("Quinta", "02", "1")));

        _geography.Verify(g => g.GetLocalityAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _locations.Verify(r => r.AddAsync(It.IsAny<Location>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCrearUnaUbicacionPredeterminadaQuiteLaMarcaDeLaAnterior()
    {
        var previous = OwnedLocation("Oficina");
        SetupValidCreate();
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([previous]);
        _locations.Setup(r => r.AddAsync(It.IsAny<Location>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        await Service.CreateAsync(_userId, new CreateLocationRequest("Casa", "02", "1", true));

        Assert.False(previous.IsDefault);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlNoEncontrarUnaUbicacionPropiaParaMarcarComoPredeterminadaRetorneFalse()
    {
        _locations.Setup(r => r.GetByIdAndOwnerAsync(It.IsAny<Guid>(), _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);

        var updated = await Service.SetDefaultAsync(Guid.NewGuid(), _userId);

        Assert.False(updated);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCambiarLaUbicacionPredeterminadaDejeSoloLaSeleccionada()
    {
        var selected = OwnedLocation("Casa");
        selected.IsDefault = false;
        var other = OwnedLocation("Oficina");
        _locations.Setup(r => r.GetByIdAndOwnerAsync(selected.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(selected);
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([selected, other]);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var updated = await Service.SetDefaultAsync(selected.Id, _userId);

        Assert.True(updated);
        Assert.True(selected.IsDefault);
        Assert.False(other.IsDefault);
    }

    [Fact]
    public async Task queAlNoEncontrarUnaUbicacionPropiaParaActualizarRetorneNull()
    {
        _locations.Setup(r => r.GetByIdAndOwnerAsync(It.IsAny<Guid>(), _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);

        var result = await Service.UpdateAsync(Guid.NewGuid(), _userId, new UpdateLocationRequest("Casa", "06", "2"));

        Assert.Null(result);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlActualizarUnaUbicacionSinNombreLanceExcepcion()
    {
        var current = OwnedLocation("Casa");
        _locations.Setup(r => r.GetByIdAndOwnerAsync(current.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service.UpdateAsync(current.Id, _userId, new UpdateLocationRequest("   ", "06", "2")));

        Assert.Equal("Ingresá un nombre para el domicilio.", exception.Message);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlActualizarUnaUbicacionConNombreDeOtroDomicilioLaRechace()
    {
        var current = OwnedLocation("Casa");
        var other = OwnedLocation("Oficina");
        _locations.Setup(r => r.GetByIdAndOwnerAsync(current.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);
        _locations.Setup(r => r.GetByOwnerAndNameAsync(_userId, "Oficina", It.IsAny<CancellationToken>()))
            .ReturnsAsync(other);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service.UpdateAsync(current.Id, _userId, new UpdateLocationRequest("Oficina", "06", "2")));

        Assert.Equal("Ya existe un domicilio activo con ese nombre.", exception.Message);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlActualizarLaLocalidadManteniendoElMismoNombreActualiceCiudadYCoordenadas()
    {
        var current = OwnedLocation("Casa");
        _locations.Setup(r => r.GetByIdAndOwnerAsync(current.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);
        _locations.Setup(r => r.GetByOwnerAndNameAsync(_userId, "Casa", It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);
        _geography.Setup(g => g.GetLocalityAsync("06", "2", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LocalityDto("2", "Pilar", "06", "Buenos Aires", -34.4587m, -58.9142m));
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await Service.UpdateAsync(current.Id, _userId, new UpdateLocationRequest("Casa", "06", "2", true));

        Assert.NotNull(result);
        Assert.Equal("Casa", result.Name);
        Assert.Equal("06", result.ProvinceGeorefId);
        Assert.Equal("Buenos Aires", result.Province);
        Assert.Equal("2", result.LocalityGeorefId);
        Assert.Equal("Pilar", result.City);
        Assert.Equal(-34.4587m, result.Latitude);
        Assert.Equal(-58.9142m, result.Longitude);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlActualizarUnaUbicacionANuevaPredeterminadaQuiteLaMarcaDeLaAnterior()
    {
        var current = OwnedLocation("Oficina");
        current.IsDefault = false;
        var previous = OwnedLocation("Casa");
        _locations.Setup(r => r.GetByIdAndOwnerAsync(current.Id, _userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);
        _locations.Setup(r => r.GetByOwnerAndNameAsync(_userId, "Oficina", It.IsAny<CancellationToken>()))
            .ReturnsAsync(current);
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([previous, current]);
        _geography.Setup(g => g.GetLocalityAsync("06", "2", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LocalityDto("2", "Pilar", "06", "Buenos Aires", -34.4587m, -58.9142m));
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var result = await Service.UpdateAsync(current.Id, _userId, new UpdateLocationRequest("Oficina", "06", "2", true));

        Assert.NotNull(result);
        Assert.True(result.IsDefault);
        Assert.False(previous.IsDefault);
    }

    private void SetupValidCreate()
    {
        _locations.Setup(r => r.GetByOwnerAndNameAsync(_userId, "Casa", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        _geography.Setup(g => g.GetLocalityAsync("02", "1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LocalityDto("1", "Palermo", "02", "Ciudad Autónoma de Buenos Aires", -34.58m, -58.43m));
    }

    private Location OwnedLocation(string name) => new()
    {
        Id = Guid.NewGuid(),
        OwnerUserId = _userId,
        Name = name,
        ProvinceGeorefId = "02",
        Province = "Ciudad Autónoma de Buenos Aires",
        LocalityGeorefId = "1",
        City = "Palermo",
        Latitude = -34.58m,
        Longitude = -58.43m,
        IsDefault = true
    };
}
