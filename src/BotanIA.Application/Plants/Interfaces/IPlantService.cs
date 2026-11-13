using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantService :
    IPlantCatalogQueryService,
    IPlantLifecycleService,
    ISeedlingLifecycleService,
    IPlantCareTaskService,
    IPlantDiagnosisService,
    IPlantPhotoService
{
}
