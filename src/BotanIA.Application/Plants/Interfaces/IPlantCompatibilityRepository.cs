using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantCompatibilityRepository
{
    Task<IEnumerable<PlantCompatibility>> GetCompatibilitiesBySpeciesIdAsync(Guid speciesId);
}