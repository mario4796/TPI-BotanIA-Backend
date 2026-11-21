using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantTimelinePdfExporter
{
    byte[] Export(PlantTimelinePdfDocument document);
}
