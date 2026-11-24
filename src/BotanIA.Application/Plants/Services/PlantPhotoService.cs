using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantPhotoService : IPlantPhotoService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IPlantPhotoRepository _plantPhotoRepository;
    private readonly IPlantPhotoStorage _plantPhotoStorage;
    private readonly IUnitOfWork _unitOfWork;

    public PlantPhotoService(
        IPlantRepository plantRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IUnitOfWork unitOfWork)
    {
        _plantRepository = plantRepository;
        _plantPhotoRepository = plantPhotoRepository;
        _plantPhotoStorage = plantPhotoStorage;
        _unitOfWork = unitOfWork;
    }

    public async Task<bool> ArchivePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var photo = await GetOwnedPlantPhotoAsync(plantId, photoId, userId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        photo.ArchivedAt ??= DateTimeOffset.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeletePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var photo = await GetOwnedPlantPhotoAsync(plantId, photoId, userId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        await _plantPhotoStorage.DeleteAsync(photo.StorageKey, cancellationToken);
        await _plantPhotoRepository.RemoveWithRelatedDiagnosisAsync(photo, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<PlantPhoto?> GetOwnedPlantPhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var photo = await _plantPhotoRepository.GetByIdAsync(photoId, cancellationToken);
        return photo?.PlantId == plantId ? photo : null;
    }

    public async Task<bool> UpdateProfilePhotoAsync(
        Guid plantId,
        Guid userId,
        Stream imageStream,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return false;
        }

        var storageKey = await _plantPhotoStorage.SaveAsync(imageStream, contentType, cancellationToken);

        var photoRecord = new PlantPhoto
        {
            PlantId = plant.Id,
            StorageKey = storageKey,
            Kind = "profile",
            AltText = plant.Name,
            CreatedAt = DateTimeOffset.UtcNow,
            CapturedAt = DateTimeOffset.UtcNow
        };

        await _plantPhotoRepository.AddAsync(photoRecord, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return true;
    }
}
