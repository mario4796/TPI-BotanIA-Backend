namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantPhotoService
{
    Task<bool> ArchivePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> DeletePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<bool> UpdateProfilePhotoAsync(
      Guid plantId,
      Guid userId,
      Stream imageStream,
      string contentType,
      CancellationToken cancellationToken = default);
}
