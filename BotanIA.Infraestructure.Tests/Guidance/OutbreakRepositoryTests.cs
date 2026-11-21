using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Repositories.Guidance;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BotanIA.Infraestructure.Tests.Guidance;

public sealed class OutbreakRepositoryTests : IDisposable
{
    private readonly BotanIADbContext _context;
    private readonly OutbreakRepository _repository;

    public OutbreakRepositoryTests()
    {
        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new BotanIADbContext(options);
        _repository = new OutbreakRepository(_context);
    }

    [Fact]
    public async Task ListRecentCasesByLocalityAndConditionAsync_FiltersLocalityConfidenceWindowAndArchived()
    {
        var now = new DateTimeOffset(2026, 11, 21, 15, 0, 0, TimeSpan.Zero);
        var species = new Species { CommonName = "Tomate", ScientificName = "Solanum lycopersicum", Category = "vegetable" };
        _context.Species.Add(species);

        var user1 = CreateUser("u1@test.com");
        var user2 = CreateUser("u2@test.com");
        var userOtherCity = CreateUser("u3@test.com");
        _context.Users.AddRange(user1, user2, userOtherCity);

        var locPalermo1 = CreateLocation(user1.Id, "02001", "Palermo");
        var locPalermo2 = CreateLocation(user2.Id, "02001", "Palermo");
        var locBelgrano = CreateLocation(userOtherCity.Id, "02002", "Belgrano");
        _context.Locations.AddRange(locPalermo1, locPalermo2, locBelgrano);

        var plantValid = new Plant { OwnerUserId = user1.Id, LocationId = locPalermo1.Id, SpeciesId = species.Id, Name = "Tomate 1" };
        var plantArchived = new Plant { OwnerUserId = user2.Id, LocationId = locPalermo2.Id, SpeciesId = species.Id, Name = "Tomate archivado", ArchivedAt = now.AddDays(-1) };
        var plantOtherCity = new Plant { OwnerUserId = userOtherCity.Id, LocationId = locBelgrano.Id, SpeciesId = species.Id, Name = "Tomate Belgrano" };
        _context.Plants.AddRange(plantValid, plantArchived, plantOtherCity);

        _context.HealthAssessments.AddRange(
            // Válido
            new HealthAssessment { PlantId = plantValid.Id, HealthStatus = "worsening", Summary = "Oídio", Source = "ai", ConditionCode = "powdery_mildew", Confidence = 0.82m, AssessedAt = now.AddDays(-2) },
            // Confianza baja
            new HealthAssessment { PlantId = plantValid.Id, HealthStatus = "mild_stress", Summary = "Duda", Source = "ai", ConditionCode = "powdery_mildew", Confidence = 0.50m, AssessedAt = now.AddDays(-1) },
            // Fuera de ventana
            new HealthAssessment { PlantId = plantValid.Id, HealthStatus = "worsening", Summary = "Viejo", Source = "ai", ConditionCode = "powdery_mildew", Confidence = 0.90m, AssessedAt = now.AddDays(-20) },
            // Planta archivada
            new HealthAssessment { PlantId = plantArchived.Id, HealthStatus = "worsening", Summary = "Archivada", Source = "ai", ConditionCode = "powdery_mildew", Confidence = 0.90m, AssessedAt = now.AddDays(-1) },
            // Otra localidad
            new HealthAssessment { PlantId = plantOtherCity.Id, HealthStatus = "worsening", Summary = "Otra ciudad", Source = "ai", ConditionCode = "powdery_mildew", Confidence = 0.90m, AssessedAt = now.AddDays(-1) });

        await _context.SaveChangesAsync();

        var cases = await _repository.ListRecentCasesByLocalityAndConditionAsync(
            "02001", "powdery_mildew", now.AddDays(-14), 0.70m);

        var sample = Assert.Single(cases);
        Assert.Equal(user1.Id, sample.OwnerUserId);
        Assert.Equal("Tomate", sample.SpeciesCommonName);
    }

    [Fact]
    public async Task ExpireStaleOutbreaksAsync_MarksOnlyExpiredActiveOutbreaks()
    {
        var now = new DateTimeOffset(2026, 11, 21, 15, 0, 0, TimeSpan.Zero);
        var stale = new InfectionOutbreak
        {
            LocalityGeorefId = "02001",
            ProvinceGeorefId = "02",
            LocalityName = "Palermo",
            ProvinceName = "CABA",
            ConditionCode = "powdery_mildew",
            AffectedUsersCount = 3,
            CasesCount = 3,
            Status = "active",
            WindowStart = now.AddDays(-20),
            DetectedAt = now.AddDays(-15),
            LastCaseAt = now.AddDays(-15),
            ExpiresAt = now.AddMinutes(-5)
        };
        var active = new InfectionOutbreak
        {
            LocalityGeorefId = "02001",
            ProvinceGeorefId = "02",
            LocalityName = "Palermo",
            ProvinceName = "CABA",
            ConditionCode = "aphids",
            AffectedUsersCount = 3,
            CasesCount = 4,
            Status = "active",
            WindowStart = now.AddDays(-5),
            DetectedAt = now.AddDays(-1),
            LastCaseAt = now.AddHours(-2),
            ExpiresAt = now.AddDays(13)
        };
        _context.InfectionOutbreaks.AddRange(stale, active);
        await _context.SaveChangesAsync();

        var expiredCount = await _repository.ExpireStaleOutbreaksAsync(now);
        await _context.SaveChangesAsync();

        Assert.Equal(1, expiredCount);
        Assert.Equal("expired", stale.Status);
        Assert.Equal("active", active.Status);
    }

    private static AppUser CreateUser(string email) => new()
    {
        Email = email,
        PasswordHash = "hash",
        DisplayName = email
    };

    private static Location CreateLocation(Guid ownerUserId, string localityId, string city) => new()
    {
        OwnerUserId = ownerUserId,
        Name = "Casa",
        ProvinceGeorefId = "02",
        Province = "CABA",
        LocalityGeorefId = localityId,
        City = city
    };

    public void Dispose() => _context.Dispose();
}
