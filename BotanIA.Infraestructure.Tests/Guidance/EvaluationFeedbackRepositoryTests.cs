using System.Text.Json;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Repositories.Guidance;
using BotanIA.Infrastructure.Repositories.Plants;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BotanIA.Infraestructure.Tests.Guidance;

public sealed class EvaluationFeedbackRepositoryTests : IDisposable
{
    private readonly BotanIADbContext _context;
    private readonly EvaluationFeedbackRepository _repository;

    public EvaluationFeedbackRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new BotanIADbContext(options);
        _repository = new EvaluationFeedbackRepository(_context);
    }

    [Fact]
    public async Task GetAuthorizedEvaluationAsync_ReturnsTargetOnlyForOwner()
    {
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        _context.Locations.Add(new Location
        {
            Id = locationId,
            OwnerUserId = ownerId,
            Name = "Casa",
            ProvinceGeorefId = "02",
            Province = "CABA",
            LocalityGeorefId = "02001",
            City = "Palermo"
        });
        _context.Plants.Add(new Plant
        {
            Id = plantId,
            OwnerUserId = ownerId,
            LocationId = locationId,
            Name = "Albahaca"
        });
        var run = new AiRun
        {
            PlantId = plantId,
            Purpose = "follow_up",
            Provider = "LM Studio",
            Model = "gemma",
            Status = "completed",
            CompletedAt = DateTimeOffset.UtcNow
        };
        _context.AiRuns.Add(run);
        await _context.SaveChangesAsync();

        var owned = await _repository.GetAuthorizedEvaluationAsync(run.Id, ownerId);
        var foreign = await _repository.GetAuthorizedEvaluationAsync(run.Id, otherUserId);

        Assert.NotNull(owned);
        Assert.Equal(locationId, owned!.LocationId);
        Assert.Equal(plantId, owned.PlantId);
        Assert.Null(foreign);
    }

    [Fact]
    public async Task RemoveWithRelatedDiagnosisAsync_DeletesAssociatedFeedbacksWithoutLeavingOrphans()
    {
        var ownerId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var storageKey = "diagnosis-photo.jpg";

        var photo = new PlantPhoto
        {
            PlantId = plantId,
            StorageKey = storageKey,
            Kind = "diagnosis"
        };
        var run = new AiRun
        {
            PlantId = plantId,
            LocationId = locationId,
            Purpose = "follow_up",
            Provider = "LM Studio",
            Model = "gemma",
            Status = "completed",
            ValidatedResult = JsonDocument.Parse($$"""{"currentPhotoStorageKey":"{{storageKey}}"}""")
        };
        var assessment = new HealthAssessment
        {
            PlantId = plantId,
            AiRunId = run.Id,
            PhotoId = photo.Id,
            HealthStatus = "mild_stress",
            Summary = "Hojas caídas",
            Source = "ai"
        };
        var feedback = new EvaluationFeedback
        {
            EvaluationId = run.Id,
            AuthorUserId = ownerId,
            LocationId = locationId,
            PlantId = plantId,
            Usefulness = "partial",
            ActionTaken = "some"
        };

        _context.PlantPhotos.Add(photo);
        _context.AiRuns.Add(run);
        _context.HealthAssessments.Add(assessment);
        _context.EvaluationFeedbacks.Add(feedback);
        await _context.SaveChangesAsync();

        var photoRepository = new PlantPhotoRepository(_context);
        await photoRepository.RemoveWithRelatedDiagnosisAsync(photo);
        await _context.SaveChangesAsync();

        Assert.Empty(await _context.EvaluationFeedbacks.ToListAsync());
        Assert.Empty(await _context.HealthAssessments.ToListAsync());
        Assert.Empty(await _context.AiRuns.ToListAsync());
        Assert.Empty(await _context.PlantPhotos.ToListAsync());
    }

    public void Dispose() => _context.Dispose();
}
