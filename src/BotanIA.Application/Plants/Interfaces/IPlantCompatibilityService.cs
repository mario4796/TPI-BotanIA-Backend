using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BotanIA.Application.Plants.Interfaces
{
    public interface IPlantCompatibilityService
    {
        Task<List<LocationAreaCompatibilityDto>> GetLocationAreaCompatibilityByScientificNameAsync(string scientificName, Guid userId, Guid locationId);
    }
}