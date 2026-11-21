using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Services;

public sealed class OutbreakQueryService : IOutbreakQueryService
{
    private readonly IOutbreakRepository _outbreakRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly TimeProvider _timeProvider;

    public OutbreakQueryService(
        IOutbreakRepository outbreakRepository,
        ILocationRepository locationRepository,
        TimeProvider? timeProvider = null)
    {
        _outbreakRepository = outbreakRepository;
        _locationRepository = locationRepository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<ActiveOutbreaksQueryResult> GetActiveForLocationAsync(
        Guid? locationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        Location? location;
        if (locationId.HasValue && locationId.Value != Guid.Empty)
        {
            location = await _locationRepository.GetByIdAndOwnerAsync(
                locationId.Value,
                userId,
                cancellationToken);
            if (location is null)
            {
                return new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.LocationNotFound, []);
            }
        }
        else
        {
            var locations = await _locationRepository.ListByOwnerAsync(userId, cancellationToken);
            location = locations.FirstOrDefault(l => l.IsDefault) ?? locations.FirstOrDefault();
            if (location is null)
            {
                return new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.Success, []);
            }
        }

        if (string.IsNullOrWhiteSpace(location.LocalityGeorefId))
        {
            return new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.Success, []);
        }

        var now = _timeProvider.GetUtcNow();
        var activeOutbreaks = await _outbreakRepository.ListActiveByLocalityAsync(
            location.LocalityGeorefId,
            now,
            cancellationToken);

        if (activeOutbreaks.Count == 0)
        {
            return new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.Success, []);
        }

        var userPlants = await _outbreakRepository.ListUserActivePlantCandidatesByLocationAsync(
            location.Id,
            userId,
            cancellationToken);

        if (userPlants.Count == 0)
        {
            return new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.Success, []);
        }

        var results = new List<ActiveOutbreakDto>();

        foreach (var outbreak in activeOutbreaks)
        {
            if (!PlantConditionCatalog.TryGet(outbreak.ConditionCode, out var condition)
                || !condition.IsOutbreakEligible)
            {
                continue;
            }

            var primarySpecies = outbreak.PrimarySpeciesName?.Trim();
            var exposedPlants = userPlants
                .Select(plant =>
                {
                    var exactMatch = !string.IsNullOrWhiteSpace(primarySpecies)
                        && !string.IsNullOrWhiteSpace(plant.SpeciesCommonName)
                        && string.Equals(plant.SpeciesCommonName.Trim(), primarySpecies, StringComparison.OrdinalIgnoreCase);

                    return new
                    {
                        Plant = plant,
                        ExactMatch = exactMatch
                    };
                })
                .Where(item => PlantConditionCatalog.AffectsPlant(
                    condition,
                    item.Plant.SpeciesCategory,
                    item.Plant.Environment,
                    item.ExactMatch))
                .OrderByDescending(item => item.ExactMatch)
                .ThenBy(item => item.Plant.PlantName, StringComparer.OrdinalIgnoreCase)
                .Select(item => new ExposedPlantDto(item.Plant.PlantId, item.Plant.PlantName, item.ExactMatch))
                .ToArray();

            if (exposedPlants.Length == 0)
            {
                continue;
            }

            results.Add(new ActiveOutbreakDto(
                Id: outbreak.Id,
                ConditionCode: condition.Code,
                ConditionName: condition.DisplayName,
                ConditionKind: condition.Kind,
                LocalityName: outbreak.LocalityName,
                ProvinceName: outbreak.ProvinceName,
                AffectedUsersCount: outbreak.AffectedUsersCount,
                CasesCount: outbreak.CasesCount,
                PrimarySpeciesName: outbreak.PrimarySpeciesName,
                WeatherContext: outbreak.WeatherContext,
                DetectedAt: outbreak.DetectedAt,
                LastCaseAt: outbreak.LastCaseAt,
                ExpiresAt: outbreak.ExpiresAt,
                PreventiveTips: condition.PreventiveTips,
                ExposedPlants: exposedPlants));
        }

        return new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.Success, results);
    }
}
