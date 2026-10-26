using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Plants.Interfaces
{
    public interface IPlantCompatibilityService
    {
        Task<List<LocationAreaCompatibilityDto>> GetLocationAreaCompatibilityBySpeciesIdAsync(Guid speciesId, Guid userId);
    }
}
