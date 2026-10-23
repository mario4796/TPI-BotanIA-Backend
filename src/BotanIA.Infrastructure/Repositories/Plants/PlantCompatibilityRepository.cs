using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public class PlantCompatibilityRepository : IPlantCompatibilityRepository
{
    private readonly BotanIADbContext _context;

    public PlantCompatibilityRepository(BotanIADbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<PlantCompatibility>> GetCompatibilitiesBySpeciesIdAsync(Guid speciesId)
    {
        return await _context.PlantCompatibilities
            .Where(p => p.SpeciesA_Id == speciesId || p.SpeciesB_Id == speciesId)
            .ToListAsync();
    }
}