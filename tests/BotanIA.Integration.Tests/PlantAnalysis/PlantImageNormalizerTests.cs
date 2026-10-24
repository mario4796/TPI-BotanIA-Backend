using BotanIA.Infrastructure.PlantAnalysis;
using SkiaSharp;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class PlantImageNormalizerTests
{
    [Fact]
    public async Task NormalizeAsync_ResizesLargeImagesAndEncodesJpeg()
    {
        using var bitmap = new SKBitmap(1600, 800);
        bitmap.Erase(SKColors.ForestGreen);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var source = new MemoryStream();
        png.SaveTo(source);
        source.Position = 0;

        var normalizer = new PlantImageNormalizer();
        await using var normalized = await normalizer.NormalizeAsync(source);
        using var normalizedCopy = new MemoryStream();
        await normalized.CopyToAsync(normalizedCopy);
        var normalizedBytes = normalizedCopy.ToArray();

        using var decoded = SKBitmap.Decode(normalizedBytes);
        Assert.NotNull(decoded);
        Assert.Equal(PlantImageNormalizer.MaximumDimension, decoded.Width);
        Assert.Equal(384, decoded.Height);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, normalizedBytes[..3]);
    }
}
