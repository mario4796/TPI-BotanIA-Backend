namespace BotanIA.Application.Plants;

public interface IPlantPhotoStorage
{
    Task<string> SaveAsync(Stream content, string contentType, CancellationToken cancellationToken = default);
}