using BotanIA.Application.Plants.Interfaces;
using SkiaSharp;

namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class PlantImageNormalizer : IPlantImageNormalizer
{
    public const int MaximumDimension = 768;
    private const int JpegQuality = 82;

    public Task<Stream> NormalizeAsync(
        Stream image,
        CancellationToken cancellationToken = default) =>
        NormalizeAsync(image, MaximumDimension, JpegQuality, cancellationToken);

    public async Task<Stream> NormalizeAsync(
        Stream image,
        int maximumDimension,
        int jpegQuality,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDimension);
        ArgumentOutOfRangeException.ThrowIfLessThan(jpegQuality, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(jpegQuality, 100);

        using var input = new MemoryStream();
        await image.CopyToAsync(input, cancellationToken);
        input.Position = 0;

        using var codec = SKCodec.Create(input);
        if (codec is null)
        {
            throw new InvalidDataException("El archivo no contiene una imagen compatible.");
        }

        using var bitmap = SKBitmap.Decode(codec);
        if (bitmap is null)
        {
            throw new InvalidDataException("El archivo no contiene una imagen compatible.");
        }

        using var orientedBitmap = ApplyOrientation(bitmap, codec.EncodedOrigin);
        var scale = Math.Min(
            1d,
            (double)maximumDimension / Math.Max(orientedBitmap.Width, orientedBitmap.Height));
        var width = Math.Max(1, (int)Math.Round(orientedBitmap.Width * scale));
        var height = Math.Max(1, (int)Math.Round(orientedBitmap.Height * scale));
        using var normalizedBitmap = orientedBitmap.Resize(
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
            canvas.DrawBitmap(
                normalizedBitmap,
                0,
                0,
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }

        using var normalizedImage = SKImage.FromBitmap(flattenedBitmap);
        using var encodedImage = normalizedImage.Encode(SKEncodedImageFormat.Jpeg, jpegQuality);
        if (encodedImage is null)
        {
            throw new InvalidDataException("No se pudo convertir la imagen a JPEG.");
        }

        var output = new MemoryStream();
        encodedImage.SaveTo(output);
        output.Position = 0;
        return output;
    }

    private static SKBitmap ApplyOrientation(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        var swapsDimensions = origin is
            SKEncodedOrigin.LeftBottom or
            SKEncodedOrigin.LeftTop or
            SKEncodedOrigin.RightBottom or
            SKEncodedOrigin.RightTop;
        var width = swapsDimensions ? bitmap.Height : bitmap.Width;
        var height = swapsDimensions ? bitmap.Width : bitmap.Height;
        var orientedBitmap = new SKBitmap(width, height, bitmap.ColorType, bitmap.AlphaType);

        var matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix
            {
                ScaleX = -1,
                ScaleY = 1,
                TransX = bitmap.Width,
                Persp2 = 1
            },
            SKEncodedOrigin.BottomRight => new SKMatrix
            {
                ScaleX = -1,
                ScaleY = -1,
                TransX = bitmap.Width,
                TransY = bitmap.Height,
                Persp2 = 1
            },
            SKEncodedOrigin.BottomLeft => new SKMatrix
            {
                ScaleX = 1,
                ScaleY = -1,
                TransY = bitmap.Height,
                Persp2 = 1
            },
            SKEncodedOrigin.LeftTop => new SKMatrix
            {
                SkewX = 1,
                SkewY = 1,
                Persp2 = 1
            },
            SKEncodedOrigin.RightTop => new SKMatrix
            {
                SkewX = -1,
                SkewY = 1,
                TransX = bitmap.Height,
                Persp2 = 1
            },
            SKEncodedOrigin.RightBottom => new SKMatrix
            {
                SkewX = -1,
                SkewY = -1,
                TransX = bitmap.Height,
                TransY = bitmap.Width,
                Persp2 = 1
            },
            SKEncodedOrigin.LeftBottom => new SKMatrix
            {
                SkewX = 1,
                SkewY = -1,
                TransY = bitmap.Width,
                Persp2 = 1
            },
            _ => SKMatrix.CreateIdentity()
        };

        using var canvas = new SKCanvas(orientedBitmap);
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(bitmap, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return orientedBitmap;
    }
}
