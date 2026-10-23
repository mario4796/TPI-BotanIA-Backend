using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Plants.Interfaces
{
    public interface IPlantCompatibilityService
    {
        Task<List<LocationCompatibilityDto>> GetLocationCompatibilityBySpeciesIdAsync(Guid speciesId, Guid userId);
    }
}
