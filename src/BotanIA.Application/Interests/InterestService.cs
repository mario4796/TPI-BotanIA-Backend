using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Interests;

public sealed class InterestService(
    IInterestRepository interestRepository,
    IPlantPhotoStorage photoStorage,
    IUnitOfWork unitOfWork) : IInterestService
{
    public async Task<IReadOnlyList<InterestItemDto>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var items = await interestRepository.GetAllByUserIdAsync(userId, cancellationToken);
        return items.Select(ToDto).ToArray();
    }

    public async Task<InterestItemDto?> GetByIdAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var item = await interestRepository.GetByIdAsync(id, userId, cancellationToken);
        return item is null ? null : ToDto(item);
    }

    public async Task<InterestItemDto> CreateAsync(
        CreateInterestCommand command,
        CancellationToken cancellationToken = default)
    {
        var commonName = command.CommonName.Trim();
        if (await interestRepository.ExistsAsync(
                command.OwnerUserId,
                commonName,
                command.ScientificName,
                cancellationToken))
        {
            throw new InvalidOperationException("Esta planta ya est? en tu lista de inter?s.");
        }

        string? photoStorageKey = null;
        try
        {
            if (command.Photo is not null && command.PhotoContentType is not null)
            {
                photoStorageKey = await photoStorage.SaveAsync(
                    command.Photo,
                    command.PhotoContentType,
                    cancellationToken);
            }

            var item = new InterestItem
            {
                OwnerUserId = command.OwnerUserId,
                CommonName = commonName,
                ScientificName = command.ScientificName?.Trim(),
                Category = command.Category?.Trim(),
                Confidence = command.Confidence.Trim(),
                Habit = command.Habit?.Trim(),
                VisualDiagnosis = command.VisualDiagnosis?.Trim(),
                WaterDemand = command.WaterDemand.Trim(),
                RecommendedLight = command.RecommendedLight?.Trim(),
                RecommendedSubstrate = command.RecommendedSubstrate?.Trim(),
                WateringCriteria = command.WateringCriteria?.Trim(),
                Warnings = command.Warnings
                    .Where(warning => !string.IsNullOrWhiteSpace(warning))
                    .Select(warning => warning.Trim())
                    .ToArray(),
                PhotoStorageKey = photoStorageKey
            };

            await interestRepository.AddAsync(item, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return ToDto(item);
        }
        catch
        {
            if (photoStorageKey is not null)
            {
                await photoStorage.DeleteAsync(photoStorageKey, CancellationToken.None);
            }

            throw;
        }
    }

    public async Task<bool> DeleteAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var item = await interestRepository.GetByIdAsync(id, userId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        interestRepository.Remove(item);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (item.PhotoStorageKey is not null)
        {
            await photoStorage.DeleteAsync(item.PhotoStorageKey, cancellationToken);
        }

        return true;
    }

    private static InterestItemDto ToDto(InterestItem item) =>
        new(
            item.Id,
            item.CommonName,
            item.ScientificName,
            item.Category,
            item.Confidence,
            item.Habit,
            item.VisualDiagnosis,
            item.WaterDemand,
            item.RecommendedLight,
            item.RecommendedSubstrate,
            item.WateringCriteria,
            item.Warnings,
            item.PhotoStorageKey,
            item.CreatedAt);
}
