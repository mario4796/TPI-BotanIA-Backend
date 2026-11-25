using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantDiagnosisPlanLimitsTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _plantId = Guid.NewGuid();
    private readonly Mock<IPlantRepository> _plants = new();
    private readonly Mock<ISpeciesRepository> _species = new();
    private readonly Mock<IPlantPhotoRepository> _photos = new();
    private readonly Mock<IPlantPhotoStorage> _storage = new();
    private readonly Mock<IAiRunRepository> _aiRuns = new();
    private readonly Mock<IHealthAssessmentRepository> _assessments = new();
    private readonly Mock<IPlantImageAnalyzer> _analyzer = new();
    private readonly Mock<IUnitOfWork> _uow = new();
    private readonly Mock<IPlanEntitlementService> _entitlements = new();

    private PlantDiagnosisService CreateService() => new(
        _plants.Object,
        _species.Object,
        _photos.Object,
        _storage.Object,
        _aiRuns.Object,
        _assessments.Object,
        _analyzer.Object,
        _uow.Object,
        planEntitlements: _entitlements.Object);

    private void SetupOwnedPlantWithReference(byte[] referenceBytes)
    {
        _plants.Setup(r => r.GetByIdAsync(_plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Plant { Id = _plantId, OwnerUserId = _userId, Name = "Ficus", LocationId = Guid.NewGuid() });
        _photos.Setup(r => r.GetComparisonReferencePhotoAsync(_plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantPhoto { Id = Guid.NewGuid(), PlantId = _plantId, StorageKey = "ref.jpg", Kind = "profile" });
        _storage.Setup(s => s.OpenReadAsync("ref.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(referenceBytes));
        _storage.Setup(s => s.SaveAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("new.jpg");
    }

    [Fact]
    public async Task WhenQuotaExceeded_ThrowsBeforeInvokingAnalyzerAndDoesNotRecordUsage()
    {
        SetupOwnedPlantWithReference([1, 2, 3]);
        _entitlements.Setup(e => e.EnsureCanRunHealthScanAsync(_userId, _plantId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlanLimitExceededException(
                PlanErrorCodes.HealthScanPlantLimitReached,
                PlanFeatures.HealthScans,
                "Límite alcanzado",
                4,
                4,
                DateTimeOffset.UtcNow.AddDays(5)));

        var service = CreateService();

        await Assert.ThrowsAsync<PlanLimitExceededException>(() =>
            service.DiagnoseByPhotoComparisonAsync(_plantId, _userId, new MemoryStream([9, 8, 7]), "image/jpeg"));

        _analyzer.Verify(a => a.ComparePlantPhotosAsync(
            It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _entitlements.Verify(e => e.RecordHealthScanUsageAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WhenImagesAreIdentical_DoesNotConsumeScanQuota()
    {
        byte[] bytes = [10, 20, 30];
        SetupOwnedPlantWithReference(bytes);
        _entitlements.Setup(e => e.EnsureCanRunHealthScanAsync(_userId, _plantId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = CreateService();
        var result = await service.DiagnoseByPhotoComparisonAsync(_plantId, _userId, new MemoryStream(bytes), "image/jpeg");

        Assert.NotNull(result);
        _entitlements.Verify(e => e.RecordHealthScanUsageAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WhenAnalyzerFails_DoesNotConsumeScanQuota()
    {
        SetupOwnedPlantWithReference([1, 2, 3]);
        _entitlements.Setup(e => e.EnsureCanRunHealthScanAsync(_userId, _plantId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _analyzer.Setup(a => a.ComparePlantPhotosAsync(
                It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("LM Studio caído"));

        var service = CreateService();

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            service.DiagnoseByPhotoComparisonAsync(_plantId, _userId, new MemoryStream([4, 5, 6]), "image/jpeg"));

        _entitlements.Verify(e => e.RecordHealthScanUsageAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task WhenDiagnosisSucceeds_RecordsScanUsageOnce()
    {
        SetupOwnedPlantWithReference([1, 2, 3]);
        _entitlements.Setup(e => e.EnsureCanRunHealthScanAsync(_userId, _plantId, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _analyzer.Setup(a => a.ComparePlantPhotosAsync(
                It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<Stream>(), It.IsAny<string>(),
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantComparisonDiagnosisDto(
                "healthy", 0.9m, "Ok", [], [], [], DateTimeOffset.UtcNow, "", "", DateTimeOffset.MinValue, ""));

        var service = CreateService();
        var result = await service.DiagnoseByPhotoComparisonAsync(_plantId, _userId, new MemoryStream([4, 5, 6]), "image/jpeg");

        Assert.NotNull(result);
        _entitlements.Verify(e => e.RecordHealthScanUsageAsync(
            _userId, _plantId, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
