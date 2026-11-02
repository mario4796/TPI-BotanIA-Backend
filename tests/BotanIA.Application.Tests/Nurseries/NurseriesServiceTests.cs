using BotanIA.Application.Locations;
using BotanIA.Application.Nurseries;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Nurseries;

public sealed class NurseriesServiceTests
{
    [Fact]
    public async Task queAlBuscarViverosCercanosLosOrdenePorDistanciaYExcluyaLosQueEstanFueraDelRadio()
    {
        var userId = Guid.NewGuid();
        var origin = Origin();
        var near = NurseryAt("Cerca", -34.588700m, -58.415800m, 5);
        var middle = NurseryAt("Medio", -34.600000m, -58.424500m, 4);
        var far = NurseryAt("Lejos", -34.000000m, -58.424500m, 5);

        var service = Service(origin, userId, [far, near, middle]);

        var result = await service.GetNearbyAsync(userId, null);

        Assert.Equal(origin.Id, result.Origin.LocationId);
        Assert.Equal(2, result.Nurseries.Count);
        Assert.Equal(near.Id, result.Nurseries[0].Id);
        Assert.True(result.Nurseries[0].IsNearest);
        Assert.Equal(middle.Id, result.Nurseries[1].Id);
        Assert.False(result.Nurseries[1].IsNearest);
        Assert.DoesNotContain(result.Nurseries, item => item.Id == far.Id);
    }

    [Fact]
    public async Task queAlConsultarUnViveroSinOpinionesRetorneValoracionNula()
    {
        var userId = Guid.NewGuid();
        var nursery = NurseryAt("Sin opiniones", -34.588000m, -58.420000m);

        var result = await Service(Origin(), userId, [nursery]).GetNearbyAsync(userId, null);

        var item = Assert.Single(result.Nurseries);
        Assert.Null(item.Rating);
        Assert.Equal(0, item.ReviewCount);
    }

    [Fact]
    public async Task queAlConsultarOpinionesRetorneLasMasRecientesPrimeroYElPromedio()
    {
        var nursery = NurseryAt("EcoSemilla", -34.588700m, -58.415800m);
        nursery.Reviews.Add(Review(nursery.Id, 5, new DateTimeOffset(2026, 10, 2, 0, 0, 0, TimeSpan.Zero), "Nueva"));
        nursery.Reviews.Add(Review(nursery.Id, 4, new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), "Vieja"));

        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(nursery.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(nursery);
        var service = new NurseriesService(Mock.Of<ILocationRepository>(), repository.Object);

        var result = await service.GetReviewsAsync(nursery.Id);

        Assert.Equal(4.5m, result.Rating);
        Assert.Equal(2, result.ReviewCount);
        Assert.Equal("Nueva", result.Reviews[0].Comment);
        Assert.Equal("Vieja", result.Reviews[1].Comment);
    }

    [Fact]
    public async Task queAlConsultarOpinionesDeUnViveroSinResenasRetorneUnaListaVacia()
    {
        var nursery = NurseryAt("Sin opiniones", -34.560000m, -58.450000m);
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(nursery.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(nursery);
        var service = new NurseriesService(Mock.Of<ILocationRepository>(), repository.Object);

        var result = await service.GetReviewsAsync(nursery.Id);

        Assert.Empty(result.Reviews);
        Assert.Null(result.Rating);
    }

    [Fact]
    public async Task queAlConsultarOpinionesDeUnViveroInexistenteLanceExcepcion()
    {
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Nursery?)null);
        var service = new NurseriesService(Mock.Of<ILocationRepository>(), repository.Object);

        await Assert.ThrowsAsync<NurseryNotFoundException>(() => service.GetReviewsAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task queAlBuscarViverosSinUbicacionPredeterminadaLanceExcepcion()
    {
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repo => repo.GetDefaultByOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        var service = new NurseriesService(locations.Object, Mock.Of<INurseryRepository>());

        await Assert.ThrowsAsync<NurseryLocationMissingException>(() => service.GetNearbyAsync(Guid.NewGuid(), null));
    }

    [Fact]
    public async Task queAlBuscarViverosConUnaUbicacionAjenaLanceExcepcion()
    {
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repo => repo.GetByIdAndOwnerAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        var service = new NurseriesService(locations.Object, Mock.Of<INurseryRepository>());

        await Assert.ThrowsAsync<NurseryOriginNotFoundException>(
            () => service.GetNearbyAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    private static NurseriesService Service(Location origin, Guid userId, IReadOnlyList<Nursery> catalog)
    {
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repo => repo.GetDefaultByOwnerAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(origin);

        var nurseries = new Mock<INurseryRepository>();
        nurseries.Setup(repo => repo.ListActiveAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(catalog);

        return new NurseriesService(locations.Object, nurseries.Object);
    }

    private static Location Origin() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Casa",
        City = "Palermo",
        Latitude = -34.587600m,
        Longitude = -58.424500m
    };

    private static Nursery NurseryAt(string name, decimal latitude, decimal longitude, params int[] ratings)
    {
        var nursery = new Nursery
        {
            Id = Guid.NewGuid(),
            Name = name,
            AddressLine = "Dirección de prueba",
            Latitude = latitude,
            Longitude = longitude,
            HoursLabel = "Abierto · cierra 19:00",
            Categories = "Plantas de interior,Macetas"
        };
        foreach (var rating in ratings)
        {
            nursery.Reviews.Add(Review(nursery.Id, rating, DateTimeOffset.UtcNow, "Comentario"));
        }

        return nursery;
    }

    private static NurseryReview Review(Guid nurseryId, int rating, DateTimeOffset createdAt, string comment) => new()
    {
        Id = Guid.NewGuid(),
        NurseryId = nurseryId,
        AuthorName = "Persona",
        Rating = rating,
        Comment = comment,
        CreatedAt = createdAt
    };
}
