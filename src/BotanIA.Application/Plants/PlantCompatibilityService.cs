using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using BotanIA.Application.Plants.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BotanIA.Application.Plants;

public class PlantCompatibilityService : IPlantCompatibilityService
{
    private readonly IPlantCompatibilityRepository _plantCompatibilityRepository;
    private readonly IPlantReadRepository _plantRepository;
    private readonly ILocationAreaRepository _locationAreaRepository;
    private readonly ISpeciesRepository _speciesRepository;

    public PlantCompatibilityService(
        IPlantReadRepository plantRepository,
        IPlantCompatibilityRepository plantCompatibilityRepository,
        ILocationAreaRepository locationAreaRepository,
        ISpeciesRepository speciesRepository)
    {
        _plantCompatibilityRepository = plantCompatibilityRepository;
        _plantRepository = plantRepository;
        _locationAreaRepository = locationAreaRepository;
        _speciesRepository = speciesRepository;
    }

    public async Task<List<LocationAreaCompatibilityDto>> GetLocationAreaCompatibilityByScientificNameAsync(string scientificName, Guid userId, Guid locationId)
    {
        var species = await _speciesRepository.GetByScientificNameAsync(scientificName);

        if (species == null)
        {
            return null;
        }

        var userAreas = await _locationAreaRepository.GetAllByLocationIdAndUserIdAsync(locationId, userId);

        var plantsCompatibility = await _plantCompatibilityRepository.GetCompatibilitiesBySpeciesIdAsync(species.Id);

        var speciesPlantCompanion = GetCompanionRelationships(species.Id, plantsCompatibility);

        var listAreaCompatibilityDto = await EvaluateLocationAreasCompatibilityAsync(userAreas, speciesPlantCompanion);

        return listAreaCompatibilityDto;
    }

    private async Task<List<LocationAreaCompatibilityDto>> EvaluateLocationAreasCompatibilityAsync(
        IEnumerable<LocationArea> userAreas,
        List<(Guid CompanionId, string RelationshipType, string Reason)> companionRules)
    {
        var listAreaCompatibilityDto = new List<LocationAreaCompatibilityDto>();

        foreach (var area in userAreas)
        {
            LocationAreaCompatibilityDto areaCompatibility = await EvaluateSingleLocationAreaAsync(companionRules, area);

            listAreaCompatibilityDto.Add(areaCompatibility);
        }

        return listAreaCompatibilityDto;
    }

    private async Task<LocationAreaCompatibilityDto> EvaluateSingleLocationAreaAsync(
        List<(Guid CompanionId, string RelationshipType, string Reason)> companionRules,
        LocationArea locationArea)
    {
        LocationAreaCompatibilityDto locationCompatibility = new LocationAreaCompatibilityDto();

        locationCompatibility.LocationId = locationArea.Id;
        locationCompatibility.LocationName = locationArea.Name;
        locationCompatibility.Details = new List<CompatibilityDetailDto>();

        var locationPlants = await _plantRepository.GetPlantsByLocationAreaId(locationArea.Id);

        List<Guid?> speciesLocationPlants = locationPlants.Select(lP => lP.SpeciesId).ToList();

        foreach (var companionData in companionRules)
        {
            if (speciesLocationPlants.Contains(companionData.CompanionId))
            {
                CompatibilityDetailDto compatibilityDetailDto = new CompatibilityDetailDto();

                var s = await _speciesRepository.GetByIdAsync(companionData.CompanionId);

                if (s != null)
                {
                    compatibilityDetailDto.CompanionPlantName = s.ScientificName;
                    compatibilityDetailDto.RelationshipType = companionData.RelationshipType;
                    compatibilityDetailDto.Reason = companionData.Reason;

                    locationCompatibility.Details.Add(compatibilityDetailDto);
                }
            }
        }

        return locationCompatibility;
    }

    private static List<(Guid CompanionId, string RelationshipType, string Reason)> GetCompanionRelationships(Guid speciesId, IEnumerable<PlantCompatibility> plantsCompatibility)
    {
        var speciesPlantCompanion = new List<(Guid CompanionId, string RelationshipType, string Reason)>();

        foreach (var pC in plantsCompatibility)
        {
            Guid companion = Guid.Empty;

            if (pC.SpeciesA_Id != speciesId && pC.SpeciesB_Id == speciesId)
            {
                companion = pC.SpeciesA_Id;
            }
            if (pC.SpeciesB_Id != speciesId && pC.SpeciesA_Id == speciesId)
            {
                companion = pC.SpeciesB_Id;
            }

            speciesPlantCompanion.Add((companion, pC.RelationshipType, pC.Reason));
        }

        return speciesPlantCompanion;
    }
}