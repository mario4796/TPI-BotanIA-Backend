using BotanIA.Application.Plants.Interfaces;
using SkiaSharp;

namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class PlantImageNormalizer : IPlantImageNormalizer
{
    public const int MaximumDimension = 768;
    private const int JpegQuality = 82;

    public async Task<Stream> NormalizeAsync(
        Stream image,
        CancellationToken cancellationToken = default)
    {
        using var input = new MemoryStream();
        await image.CopyToAsync(input, cancellationToken);
        input.Position = 0;

        using var bitmap = SKBitmap.Decode(input);
        if (bitmap is null)
        {
            throw new InvalidDataException("El archivo no contiene una imagen compatible.");
        }

        var scale = Math.Min(
            1d,
            (double)MaximumDimension / Math.Max(bitmap.Width, bitmap.Height));
        var width = Math.Max(1, (int)Math.Round(bitmap.Width * scale));
        var height = Math.Max(1, (int)Math.Round(bitmap.Height * scale));
        using var normalizedBitmap = bitmap.Resize(
            new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        if (normalizedBitmap is null)
        {
            throw new InvalidDataException("No se pudo procesar la imagen seleccionada.");
        }

        using var flattenedBitmap = new SKBitmap(
            width,
            height,
            SKColorType.Rgba8888,
            SKAlphaType.Premul);
        using (var canvas = new SKCanvas(flattenedBitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(normalizedBitmap, 0, 0);
        }

        using var normalizedImage = SKImage.FromBitmap(flattenedBitmap);
        using var encodedImage = normalizedImage.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        if (encodedImage is null)
        {
            throw new InvalidDataException("No se pudo convertir la imagen a JPEG.");
        }

        var output = new MemoryStream();
        encodedImage.SaveTo(output);
        output.Position = 0;
        return output;
    }
}
