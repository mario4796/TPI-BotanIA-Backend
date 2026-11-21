namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantImageNormalizer
{
    Task<Stream> NormalizeAsync(Stream image, CancellationToken cancellationToken = default);

    Task<Stream> NormalizeAsync(
        Stream image,
        int maximumDimension,
        int jpegQuality,
        CancellationToken cancellationToken = default) =>
        NormalizeAsync(image, cancellationToken);
}
