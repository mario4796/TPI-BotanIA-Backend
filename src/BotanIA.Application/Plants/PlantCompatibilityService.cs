using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants;

public class PlantCompatibilityService : IPlantCompatibilityService
{
    private readonly IPlantCompatibilityRepository _plantCompatibilityRepository;
    private readonly IPlantRepository _plantRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly ISpeciesRepository _speciesRepository;

    public PlantCompatibilityService(
        IPlantRepository plantRepository,
        IPlantCompatibilityRepository plantCompatibilityRepository,
        ILocationRepository locationRepository,
        ISpeciesRepository speciesRepository)
    {
        _plantCompatibilityRepository = plantCompatibilityRepository;
        _plantRepository = plantRepository;
        _locationRepository = locationRepository;
        _speciesRepository = speciesRepository;
    }

    public async Task<List<LocationCompatibilityDto>> GetLocationCompatibilityBySpeciesIdAsync(Guid speciesId, Guid userId)
    {
        var userLocations = await _locationRepository.GetAllByUserIdAsync(userId);

        var plantsCompatibility = await _plantCompatibilityRepository.GetCompatibilitiesBySpeciesIdAsync(speciesId);

        var speciesPlantCompanion = GetCompanionRelationships(speciesId, plantsCompatibility);

        var listLocationCompatibilityDto = await EvaluateLocationsCompatibilityAsync(userLocations, speciesPlantCompanion);

        return listLocationCompatibilityDto;
    }

    private async Task<List<LocationCompatibilityDto>> EvaluateLocationsCompatibilityAsync(
        IEnumerable<Location> userLocations,
        List<(Guid CompanionId, string RelationshipType, string Reason)> companionRules)
    {
        var listLocationCompatibilityDto = new List<LocationCompatibilityDto>();


        foreach (var location in userLocations)
        {
            LocationCompatibilityDto locationCompatibility = await EvaluateSingleLocationAsync(companionRules, location);

            listLocationCompatibilityDto.Add(locationCompatibility);
        }

        return listLocationCompatibilityDto;
    }

    private async Task<LocationCompatibilityDto> EvaluateSingleLocationAsync(List<(Guid CompanionId, string RelationshipType, string Reason)> companionRules, Location location)
    {
        LocationCompatibilityDto locationCompatibility = new LocationCompatibilityDto();
        locationCompatibility.LocationId = location.Id;
        locationCompatibility.LocationName = location.Name;
        locationCompatibility.Details = new List<CompatibilityDetailDto>();

        var locationPlants = await _plantRepository.GetPlantsByLocationId(location.Id);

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