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
        var near = Place("cerca", "Cerca", -34.588700m, -58.415800m, 4.8m, 32);
        var middle = Place("medio", "Medio", -34.600000m, -58.424500m, 4.2m, 11);
        var far = Place("lejos", "Lejos", -34.000000m, -58.424500m, 5m, 80);
        var places = new FakePlaces([far, near, middle]);
        var repository = RepositoryThatAssignsIds();

        var result = await Service(origin, userId, places, repository.Object).GetNearbyAsync(userId, null);

        Assert.Equal(origin.Id, result.Origin.LocationId);
        Assert.Equal(2, result.Nurseries.Count);
        Assert.Equal("Cerca", result.Nurseries[0].Name);
        Assert.True(result.Nurseries[0].IsNearest);
        Assert.Equal("cerca", result.Nurseries[0].GooglePlaceId);
        Assert.Equal(4.8m, result.Nurseries[0].Rating);
        Assert.Equal(32, result.Nurseries[0].ReviewCount);
        Assert.Equal("Medio", result.Nurseries[1].Name);
        Assert.False(result.Nurseries[1].IsNearest);
        Assert.DoesNotContain(result.Nurseries, item => item.Name == "Lejos");
        repository.Verify(repo => repo.UpsertAsync(
            It.Is<IReadOnlyList<NurseryPlace>>(saved => saved.Count == 2 && saved[0].PlaceId == "cerca"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlConsultarUnViveroSinValoracionDeGoogleRetorneValoracionNula()
    {
        var userId = Guid.NewGuid();
        var places = new FakePlaces([Place("sin", "Sin opiniones", -34.588000m, -58.420000m, null, 0)]);

        var result = await Service(Origin(), userId, places, RepositoryThatAssignsIds().Object).GetNearbyAsync(userId, null);

        var item = Assert.Single(result.Nurseries);
        Assert.Null(item.Rating);
        Assert.Equal(0, item.ReviewCount);
    }

    [Fact]
    public async Task queAlConsultarOpinionesRetorneLasDeGoogleMasRecientesPrimero()
    {
        var nursery = SavedNursery("places/eco");
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(nursery.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(nursery);
        var places = new FakePlaces([])
        {
            Reviews = new NurseryPlaceReviews(
                4.6m,
                120,
                "https://maps.google.com/?cid=1",
                [
                    Review("nuevo", 5, new DateTimeOffset(2026, 10, 2, 0, 0, 0, TimeSpan.Zero), "Nueva"),
                    Review("viejo", 4, new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero), "Vieja")
                ])
        };

        var result = await Service(Origin(), Guid.NewGuid(), places, repository.Object).GetReviewsAsync(nursery.Id);

        Assert.Equal(4.6m, result.Rating);
        Assert.Equal(120, result.ReviewCount);
        Assert.Equal("https://maps.google.com/?cid=1", result.GoogleMapsUri);
        Assert.Equal("Nueva", result.Reviews[0].Comment);
        Assert.Equal("https://maps.google.com/contrib/nuevo", result.Reviews[0].AuthorUri);
        Assert.Equal("Vieja", result.Reviews[1].Comment);
    }

    [Fact]
    public async Task queAlConsultarOpinionesDeUnViveroSinResenasRetorneUnaListaVacia()
    {
        var nursery = SavedNursery("places/vacio");
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(nursery.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(nursery);
        var places = new FakePlaces([])
        {
            Reviews = new NurseryPlaceReviews(null, 0, null, [])
        };

        var result = await Service(Origin(), Guid.NewGuid(), places, repository.Object).GetReviewsAsync(nursery.Id);

        Assert.Empty(result.Reviews);
        Assert.Null(result.Rating);
    }

    [Fact]
    public async Task queAlConsultarOpinionesDeUnViveroInexistenteLanceExcepcion()
    {
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Nursery?)null);

        await Assert.ThrowsAsync<NurseryNotFoundException>(() =>
            Service(Origin(), Guid.NewGuid(), new FakePlaces([]), repository.Object).GetReviewsAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task queAlConsultarOpinionesDeUnViveroSinPlaceIdLanceExcepcion()
    {
        var nursery = SavedNursery(null);
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.GetActiveByIdAsync(nursery.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(nursery);

        await Assert.ThrowsAsync<NurseryNotFoundException>(() =>
            Service(Origin(), Guid.NewGuid(), new FakePlaces([]), repository.Object).GetReviewsAsync(nursery.Id));
    }

    [Fact]
    public async Task queAlBuscarViverosSinUbicacionPredeterminadaLanceExcepcion()
    {
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repo => repo.GetDefaultByOwnerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        var service = new NurseriesService(locations.Object, Mock.Of<INurseryRepository>(), new FakePlaces([]));

        await Assert.ThrowsAsync<NurseryLocationMissingException>(() => service.GetNearbyAsync(Guid.NewGuid(), null));
    }

    [Fact]
    public async Task queAlBuscarViverosConUnaUbicacionAjenaLanceExcepcion()
    {
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repo => repo.GetByIdAndOwnerAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        var service = new NurseriesService(locations.Object, Mock.Of<INurseryRepository>(), new FakePlaces([]));

        await Assert.ThrowsAsync<NurseryOriginNotFoundException>(
            () => service.GetNearbyAsync(Guid.NewGuid(), Guid.NewGuid()));
    }

    private static NurseriesService Service(
        Location origin,
        Guid userId,
        FakePlaces places,
        INurseryRepository nurseries)
    {
        var locations = new Mock<ILocationRepository>();
        locations.Setup(repo => repo.GetDefaultByOwnerAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(origin);
        return new NurseriesService(locations.Object, nurseries, places);
    }

    private static Mock<INurseryRepository> RepositoryThatAssignsIds()
    {
        var repository = new Mock<INurseryRepository>();
        repository.Setup(repo => repo.UpsertAsync(It.IsAny<IReadOnlyList<NurseryPlace>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<NurseryPlace> places, CancellationToken _) => places.Select(place => new Nursery
            {
                Id = Guid.NewGuid(),
                GooglePlaceId = place.PlaceId,
                Name = place.Name,
                AddressLine = place.Address,
                Latitude = place.Latitude,
                Longitude = place.Longitude,
                HoursLabel = place.HoursLabel,
                Categories = place.Category
            }).ToArray());
        return repository;
    }

    private static Location Origin() => new()
    {
        Id = Guid.NewGuid(),
        Name = "Casa",
        City = "Palermo",
        Latitude = -34.587600m,
        Longitude = -58.424500m
    };

    private static Nursery SavedNursery(string? placeId) => new()
    {
        Id = Guid.NewGuid(),
        GooglePlaceId = placeId,
        Name = "Vivero real",
        AddressLine = "Dirección",
        Latitude = -34.58m,
        Longitude = -58.42m,
        HoursLabel = "Abierto",
        Categories = "Vivero"
    };

    private static NurseryPlace Place(
        string placeId,
        string name,
        decimal latitude,
        decimal longitude,
        decimal? rating,
        int reviewCount) =>
        new(placeId, name, "Dirección", latitude, longitude, "Abierto", "Vivero", rating, reviewCount, "https://maps.google.com/?cid=" + placeId);

    private static NurseryPlaceReview Review(string sourceId, int rating, DateTimeOffset publishedAt, string comment) =>
        new(sourceId, "Persona", "https://maps.google.com/contrib/" + sourceId, rating, comment, publishedAt);

    private sealed class FakePlaces(IReadOnlyList<NurseryPlace> places) : INurseryPlacesProvider
    {
        public NurseryPlaceReviews Reviews { get; init; } = new(null, 0, null, []);

        public Task<IReadOnlyList<NurseryPlace>> SearchAsync(
            decimal latitude,
            decimal longitude,
            int radiusMeters,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(places);

        public Task<NurseryPlaceReviews> GetReviewsAsync(string placeId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Reviews);
    }
}
