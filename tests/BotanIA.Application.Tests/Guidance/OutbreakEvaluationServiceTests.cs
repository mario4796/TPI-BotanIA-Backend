using BotanIA.Application.Climate;
using BotanIA.Application.Guidance;
using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Guidance.Services;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Application.Tests.Guidance;

public sealed class OutbreakEvaluationServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 21, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task queCincoCasosDelMismoUsuarioNoDisparenFoco()
    {
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plant = new Plant { Id = Guid.NewGuid(), OwnerUserId = userId, LocationId = locationId, Name = "Tomate 1", Environment = "outdoor" };
        var assessment = new HealthAssessment
        {
            PlantId = plant.Id,
            ConditionCode = "powdery_mildew",
            Confidence = 0.85m,
            AssessedAt = FixedNow
        };

        var outbreakRepo = new Mock<IOutbreakRepository>(MockBehavior.Strict);
        outbreakRepo
            .Setup(r => r.ListRecentCasesByLocalityAndConditionAsync(
                "02001", "powdery_mildew", FixedNow.AddDays(-14), 0.70m, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Enumerable.Range(0, 5)
                .Select(i => new OutbreakCaseSample(Guid.NewGuid(), Guid.NewGuid(), userId, "Tomate", "Solanum lycopersicum", FixedNow.AddDays(-i)))
                .ToArray());

        var locationRepo = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepo
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateLocation(locationId, userId, "02001", "Palermo"));

        var notificationRepo = new Mock<INotificationRepository>(MockBehavior.Strict);
        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var service = CreateService(outbreakRepo.Object, locationRepo.Object, notificationRepo.Object, uow.Object);

        var result = await service.EvaluateAfterDiagnosisAsync(plant, new Species { CommonName = "Tomate" }, assessment);

        Assert.Null(result);
        uow.VerifyNoOtherCalls();
        notificationRepo.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queTresUsuariosDistintosCreenFocoNotifiquenATercerUsuarioYVecinosCompatiblesSinMolestarCactus()
    {
        var user1 = Guid.NewGuid();
        var user2 = Guid.NewGuid();
        var user3Trigger = Guid.NewGuid();
        var neighborTomatoUser = Guid.NewGuid();
        var neighborBasilUser = Guid.NewGuid();
        var neighborCactusUser = Guid.NewGuid();
        var locationId = Guid.NewGuid();

        var triggerPlant = new Plant
        {
            Id = Guid.NewGuid(),
            OwnerUserId = user3Trigger,
            LocationId = locationId,
            Name = "Tomate cherry",
            Environment = "outdoor"
        };
        var assessment = new HealthAssessment
        {
            PlantId = triggerPlant.Id,
            ConditionCode = "powdery_mildew",
            Confidence = 0.88m,
            AssessedAt = FixedNow
        };

        InfectionOutbreak? addedOutbreak = null;
        var addedNotifications = new List<Notification>();
        IReadOnlyCollection<NotificationDispatchItem>? dispatched = null;

        var outbreakRepo = new Mock<IOutbreakRepository>(MockBehavior.Strict);
        outbreakRepo
            .Setup(r => r.ListRecentCasesByLocalityAndConditionAsync(
                "02001", "powdery_mildew", FixedNow.AddDays(-14), 0.70m, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new OutbreakCaseSample(Guid.NewGuid(), Guid.NewGuid(), user1, "Tomate", "Solanum lycopersicum", FixedNow.AddDays(-3)),
                new OutbreakCaseSample(Guid.NewGuid(), Guid.NewGuid(), user2, "Tomate", "Solanum lycopersicum", FixedNow.AddDays(-1)),
                new OutbreakCaseSample(assessment.Id, triggerPlant.Id, user3Trigger, "Tomate", "Solanum lycopersicum", FixedNow)
            ]);
        outbreakRepo
            .Setup(r => r.GetActiveByLocalityAndConditionAsync("02001", "powdery_mildew", It.IsAny<CancellationToken>()))
            .ReturnsAsync((InfectionOutbreak?)null);
        outbreakRepo
            .Setup(r => r.AddOutbreakAsync(It.IsAny<InfectionOutbreak>(), It.IsAny<CancellationToken>()))
            .Callback<InfectionOutbreak, CancellationToken>((o, _) => addedOutbreak = o)
            .Returns(Task.CompletedTask);
        outbreakRepo
            .Setup(r => r.ListNotifiedUserIdsForOutbreakAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new HashSet<Guid>());

        var neighborTomatoPlantId = Guid.NewGuid();
        var neighborBasilPlantId = Guid.NewGuid();
        outbreakRepo
            .Setup(r => r.ListActivePlantCandidatesByLocalityAsync("02001", It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new OutbreakRecipientPlantCandidate(user3Trigger, triggerPlant.Id, "Tomate cherry", "Tomate", "Solanum lycopersicum", "vegetable", "outdoor"),
                new OutbreakRecipientPlantCandidate(neighborTomatoUser, Guid.NewGuid(), "Albahaca balcón", "Albahaca", "Ocimum basilicum", "Aromáticas", "covered"),
                new OutbreakRecipientPlantCandidate(neighborTomatoUser, neighborTomatoPlantId, "Tomate perita", "Tomate", "Solanum lycopersicum", "Vegetales", "outdoor"),
                new OutbreakRecipientPlantCandidate(neighborBasilUser, neighborBasilPlantId, "Albahaca", "Albahaca", "Ocimum basilicum", "Aromáticas", "covered"),
                new OutbreakRecipientPlantCandidate(neighborCactusUser, Guid.NewGuid(), "Cactus living", "Mammillaria", "Mammillaria spinosissima", "Suculentas", "indoor")
            ]);

        var locationRepo = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepo
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, user3Trigger, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateLocation(locationId, user3Trigger, "02001", "Palermo"));

        var notificationRepo = new Mock<INotificationRepository>(MockBehavior.Strict);
        notificationRepo
            .Setup(r => r.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => addedNotifications.Add(n))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var dispatcher = new Mock<INotificationDispatcher>(MockBehavior.Strict);
        dispatcher
            .Setup(d => d.DispatchBatchAsync(It.IsAny<IReadOnlyCollection<NotificationDispatchItem>>(), It.IsAny<CancellationToken>()))
            .Callback<IReadOnlyCollection<NotificationDispatchItem>, CancellationToken>((items, _) => dispatched = items)
            .Returns(Task.CompletedTask);

        var weather = new Mock<IWeatherService>(MockBehavior.Strict);
        weather
            .Setup(w => w.GetByLocationIdAsync(locationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new WeatherDto(
                new WeatherLocationDto(locationId, "Casa", "Palermo", "CABA", "AR", -34.58m, -58.42m, "America/Argentina/Buenos_Aires"),
                new CurrentWeatherDto(FixedNow, 23m, 23m, 84, 1012, 12m, 180, 40, 10000, 1.2m, 801, "Clouds", "algo nublado", "02d"),
                [],
                [],
                FixedNow,
                "openweather"));

        var service = CreateService(
            outbreakRepo.Object,
            locationRepo.Object,
            notificationRepo.Object,
            uow.Object,
            dispatcher.Object,
            weather.Object);

        var result = await service.EvaluateAfterDiagnosisAsync(
            triggerPlant,
            new Species { CommonName = "Tomate", ScientificName = "Solanum lycopersicum", Category = "vegetable" },
            assessment);

        Assert.NotNull(result);
        Assert.NotNull(addedOutbreak);
        Assert.Equal("powdery_mildew", addedOutbreak!.ConditionCode);
        Assert.Equal(3, addedOutbreak.AffectedUsersCount);
        Assert.Equal(3, addedOutbreak.CasesCount);
        Assert.Equal("Tomate", addedOutbreak.PrimarySpeciesName);
        Assert.Contains("84 % humedad", addedOutbreak.WeatherContext);

        // Reciben: user3Trigger (tercer usuario), neighborTomatoUser (1 sola alerta pese a 2 plantas), neighborBasilUser.
        // NO recibe: neighborCactusUser (suculenta excluida de oídio).
        Assert.Equal(3, addedNotifications.Count);
        Assert.DoesNotContain(addedNotifications, n => n.UserId == neighborCactusUser);

        var triggerNotif = Assert.Single(addedNotifications, n => n.UserId == user3Trigger);
        Assert.Equal("outbreak", triggerNotif.SourceType);
        Assert.Equal(addedOutbreak.Id, triggerNotif.SourceId);
        Assert.Equal(triggerPlant.Id, triggerNotif.TargetId);
        Assert.Contains("coincide con otros casos anónimos", triggerNotif.Body);

        var tomatoNeighborNotif = Assert.Single(addedNotifications, n => n.UserId == neighborTomatoUser);
        Assert.Equal(neighborTomatoPlantId, tomatoNeighborNotif.TargetId);
        Assert.Contains("1 planta compatible más", tomatoNeighborNotif.Body);

        var basilNeighborNotif = Assert.Single(addedNotifications, n => n.UserId == neighborBasilUser);
        Assert.Equal(neighborBasilPlantId, basilNeighborNotif.TargetId);
        Assert.Contains("Aviso preventivo", basilNeighborNotif.Title);

        Assert.NotNull(dispatched);
        Assert.Equal(3, dispatched!.Count);
        uow.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queUnCuartoCasoActualiceElFocoSinRenotificarUsuariosYaAlertados()
    {
        var userAlreadyNotified = Guid.NewGuid();
        var userNewNeighbor = Guid.NewGuid();
        var user4 = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var existingOutbreak = new InfectionOutbreak
        {
            Id = Guid.NewGuid(),
            LocalityGeorefId = "02001",
            ProvinceGeorefId = "02",
            LocalityName = "Palermo",
            ProvinceName = "CABA",
            ConditionCode = "aphids",
            AffectedUsersCount = 3,
            CasesCount = 3,
            Status = "active",
            WindowStart = FixedNow.AddDays(-14),
            DetectedAt = FixedNow.AddDays(-2),
            LastCaseAt = FixedNow.AddDays(-1),
            ExpiresAt = FixedNow.AddDays(13)
        };

        var plant = new Plant { Id = Guid.NewGuid(), OwnerUserId = user4, LocationId = locationId, Name = "Rosal", Environment = "outdoor" };
        var assessment = new HealthAssessment { PlantId = plant.Id, ConditionCode = "aphids", Confidence = 0.80m, AssessedAt = FixedNow };

        var addedNotifications = new List<Notification>();
        var outbreakRepo = new Mock<IOutbreakRepository>(MockBehavior.Strict);
        outbreakRepo
            .Setup(r => r.ListRecentCasesByLocalityAndConditionAsync("02001", "aphids", FixedNow.AddDays(-14), 0.70m, It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new OutbreakCaseSample(Guid.NewGuid(), Guid.NewGuid(), userAlreadyNotified, "Rosal", "Rosa", FixedNow.AddDays(-2)),
                new OutbreakCaseSample(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Rosal", "Rosa", FixedNow.AddDays(-1)),
                new OutbreakCaseSample(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Tomate", "Solanum lycopersicum", FixedNow.AddDays(-1)),
                new OutbreakCaseSample(assessment.Id, plant.Id, user4, "Rosal", "Rosa", FixedNow)
            ]);
        outbreakRepo
            .Setup(r => r.GetActiveByLocalityAndConditionAsync("02001", "aphids", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingOutbreak);
        outbreakRepo
            .Setup(r => r.ListNotifiedUserIdsForOutbreakAsync(existingOutbreak.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([userAlreadyNotified, user4]);
        outbreakRepo
            .Setup(r => r.ListActivePlantCandidatesByLocalityAsync("02001", It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new OutbreakRecipientPlantCandidate(userAlreadyNotified, Guid.NewGuid(), "Rosal viejo", "Rosal", "Rosa", "flower", "outdoor"),
                new OutbreakRecipientPlantCandidate(user4, plant.Id, "Rosal", "Rosal", "Rosa", "flower", "outdoor"),
                new OutbreakRecipientPlantCandidate(userNewNeighbor, Guid.NewGuid(), "Cactus nuevo", "Tuna", "Opuntia", "Suculentas", "outdoor")
            ]);

        var locationRepo = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepo
            .Setup(r => r.GetByIdAndOwnerAsync(locationId, user4, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateLocation(locationId, user4, "02001", "Palermo"));

        var notificationRepo = new Mock<INotificationRepository>(MockBehavior.Strict);
        notificationRepo
            .Setup(r => r.AddAsync(It.IsAny<Notification>(), It.IsAny<CancellationToken>()))
            .Callback<Notification, CancellationToken>((n, _) => addedNotifications.Add(n))
            .Returns(Task.CompletedTask);

        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = CreateService(outbreakRepo.Object, locationRepo.Object, notificationRepo.Object, uow.Object);

        var result = await service.EvaluateAfterDiagnosisAsync(plant, new Species { CommonName = "Rosal" }, assessment);

        Assert.Same(existingOutbreak, result);
        Assert.Equal(4, existingOutbreak.AffectedUsersCount);
        Assert.Equal(4, existingOutbreak.CasesCount);
        var onlyNotif = Assert.Single(addedNotifications);
        Assert.Equal(userNewNeighbor, onlyNotif.UserId);
    }

    [Theory]
    [InlineData("overwatering_root_rot", 0.95)]
    [InlineData("powdery_mildew", 0.55)]
    [InlineData(null, 0.90)]
    public async Task queCondicionAbioticaOConfianzaBajaNoConsulteFocos(string? conditionCode, double confidence)
    {
        var plant = new Plant { Id = Guid.NewGuid(), OwnerUserId = Guid.NewGuid(), LocationId = Guid.NewGuid(), Name = "Potus" };
        var assessment = new HealthAssessment { PlantId = plant.Id, ConditionCode = conditionCode, Confidence = (decimal)confidence };

        var outbreakRepo = new Mock<IOutbreakRepository>(MockBehavior.Strict);
        var locationRepo = new Mock<ILocationRepository>(MockBehavior.Strict);
        var notificationRepo = new Mock<INotificationRepository>(MockBehavior.Strict);
        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);

        var service = CreateService(outbreakRepo.Object, locationRepo.Object, notificationRepo.Object, uow.Object);

        var result = await service.EvaluateAfterDiagnosisAsync(plant, null, assessment);

        Assert.Null(result);
        outbreakRepo.VerifyNoOtherCalls();
        locationRepo.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task quePlantDiagnosisServiceGuardeConditionCodeYNoFalleSiFallaLaEvaluacionDeFocos()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant { Id = plantId, OwnerUserId = userId, LocationId = Guid.NewGuid(), Name = "Tomate" };
        var refPhoto = new PlantPhoto { PlantId = plantId, StorageKey = "ref.jpg", Kind = "profile" };
        HealthAssessment? savedAssessment = null;

        var plantRepo = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepo.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>())).ReturnsAsync(plant);

        var photoRepo = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepo.Setup(r => r.GetComparisonReferencePhotoAsync(plantId, It.IsAny<CancellationToken>())).ReturnsAsync(refPhoto);
        photoRepo.Setup(r => r.AddAsync(It.IsAny<PlantPhoto>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorage.Setup(s => s.OpenReadAsync("ref.jpg", It.IsAny<CancellationToken>())).ReturnsAsync(new MemoryStream([1, 2, 3]));
        photoStorage.Setup(s => s.SaveAsync(It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>())).ReturnsAsync("diag.jpg");

        var aiRunRepo = new Mock<IAiRunRepository>(MockBehavior.Strict);
        aiRunRepo.Setup(r => r.AddAsync(It.IsAny<AiRun>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);

        var assessmentRepo = new Mock<IHealthAssessmentRepository>(MockBehavior.Strict);
        assessmentRepo
            .Setup(r => r.AddAsync(It.IsAny<HealthAssessment>(), It.IsAny<CancellationToken>()))
            .Callback<HealthAssessment, CancellationToken>((a, _) => savedAssessment = a)
            .Returns(Task.CompletedTask);

        var analyzer = new Mock<IPlantImageAnalyzer>(MockBehavior.Strict);
        analyzer
            .Setup(a => a.ComparePlantPhotosAsync(
                It.IsAny<Stream>(), "image/jpeg", It.IsAny<Stream>(), "image/jpeg",
                "Tomate", "", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantComparisonDiagnosisDto(
                "worsening", 0.85m, "Se observa polvillo blanco.", ["Polvillo blanco en hojas"], ["Posible oídio"], ["Evitar mojar hojas"],
                FixedNow, "", "", DateTimeOffset.MinValue, "",
                ConditionCode: "Oídio"));

        var uow = new Mock<IUnitOfWork>(MockBehavior.Strict);
        uow.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var outbreakService = new Mock<IOutbreakEvaluationService>(MockBehavior.Strict);
        outbreakService
            .Setup(o => o.EvaluateAfterDiagnosisAsync(plant, null, It.IsAny<HealthAssessment>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Error simulado en evaluación de focos"));

        var diagnosisService = new PlantDiagnosisService(
            plantRepo.Object,
            Mock.Of<ISpeciesRepository>(),
            photoRepo.Object,
            photoStorage.Object,
            aiRunRepo.Object,
            assessmentRepo.Object,
            analyzer.Object,
            uow.Object,
            contextBuilder: null,
            outbreakEvaluationService: outbreakService.Object);

        using var currentPhoto = new MemoryStream([4, 5, 6]);
        var dto = await diagnosisService.DiagnoseByPhotoComparisonAsync(plantId, userId, currentPhoto, "image/jpeg");

        Assert.NotNull(dto);
        Assert.Equal("powdery_mildew", dto!.ConditionCode);
        Assert.Equal("Oídio", dto.ConditionName);
        Assert.NotNull(savedAssessment);
        Assert.Equal("powdery_mildew", savedAssessment!.ConditionCode);
        Assert.Equal("Empeorando", savedAssessment.ConditionLabel);
        outbreakService.Verify(o => o.EvaluateAfterDiagnosisAsync(plant, null, savedAssessment, It.IsAny<CancellationToken>()), Times.Once);
    }

    private static OutbreakEvaluationService CreateService(
        IOutbreakRepository outbreakRepo,
        ILocationRepository locationRepo,
        INotificationRepository notificationRepo,
        IUnitOfWork uow,
        INotificationDispatcher? dispatcher = null,
        IWeatherService? weather = null) =>
        new(
            outbreakRepo,
            locationRepo,
            notificationRepo,
            uow,
            dispatcher,
            weather,
            Options.Create(new OutbreakOptions()),
            new FixedTimeProvider(FixedNow));

    private static Location CreateLocation(Guid id, Guid ownerUserId, string localityGeorefId, string city) => new()
    {
        Id = id,
        OwnerUserId = ownerUserId,
        Name = "Casa",
        ProvinceGeorefId = "02",
        Province = "CABA",
        LocalityGeorefId = localityGeorefId,
        City = city
    };

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
