namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantImageNormalizer
{
    Task<Stream> NormalizeAsync(Stream image, CancellationToken cancellationToken = default);
}
