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
        var listLocationCompatibilityDto = new List<LocationCompatibilityDto>();

        var userLocations = await _locationRepository.GetAllByUserIdAsync(userId);

        IEnumerable<PlantCompatibility> plantsCompatibility = await _plantCompatibilityRepository.GetCompatibilitiesBySpeciesIdAsync(speciesId);

        var speciesPlantCompanion = new List<(Guid CompanionId, string RelationshipType, string Reason)>();

        foreach (var fila in plantsCompatibility){

            Guid companion = Guid.Empty;

            if ( fila.SpeciesA_Id != speciesId && fila.SpeciesB_Id == speciesId)
            {
                companion = fila.SpeciesA_Id;
            }
            if (fila.SpeciesB_Id != speciesId && fila.SpeciesA_Id == speciesId)
            {
                companion = fila.SpeciesB_Id;
            }

            speciesPlantCompanion.Add((companion, fila.RelationshipType, fila.Reason));
        }
                

        foreach(var location in userLocations)
        {
            LocationCompatibilityDto locationCompatibility = new LocationCompatibilityDto();
            locationCompatibility.LocationId = location.Id;
            locationCompatibility.LocationName = location.Name;
            locationCompatibility.Details = new List<CompatibilityDetailDto>();

            var locationPlants = await _plantRepository.GetPlantsByLocationId(location.Id);

            List<Guid?> speciesLocationPlants = locationPlants.Select( lP => lP.SpeciesId).ToList();

            foreach (var companionData in speciesPlantCompanion)
            {
                if (speciesLocationPlants.Contains(companionData.CompanionId))
                {
                    CompatibilityDetailDto compatibilityDetailDto = new CompatibilityDetailDto();

                    var s = await _speciesRepository.GetByIdAsync(companionData.CompanionId);

                    if(s != null) { 
                        compatibilityDetailDto.CompanionPlantName = s.ScientificName;
                        compatibilityDetailDto.RelationshipType = companionData.RelationshipType;
                        compatibilityDetailDto.Reason = companionData.Reason;
                        
                        locationCompatibility.Details.Add(compatibilityDetailDto);
                    }

                }
            }


            listLocationCompatibilityDto.Add(locationCompatibility);
        }

        return listLocationCompatibilityDto;
    }
}