using BotanIA.Infrastructure.PlantAnalysis;
using SkiaSharp;

namespace BotanIA.Integration.Tests.PlantAnalysis;

public sealed class PlantImageNormalizerTests
{
    [Fact]
    public async Task queAlNormalizarUnaImagenGrandeReduzcaSuTamanoYLaCodifiqueComoJpeg()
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

    [Fact]
    public async Task queAlNormalizarUnaImagenApliqueLaRotacionExifAntesDeRedimensionar()
    {
        using var bitmap = new SKBitmap(80, 40);
        bitmap.Erase(SKColors.Red);
        using (var canvas = new SKCanvas(bitmap))
        using (var paint = new SKPaint { Color = SKColors.Blue })
        {
            canvas.DrawRect(new SKRect(40, 0, 80, 40), paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 100);
        using var source = new MemoryStream(AddExifOrientation(jpeg.ToArray(), 6));

        var normalizer = new PlantImageNormalizer();
        await using var normalized = await normalizer.NormalizeAsync(source);
        using var decoded = SKBitmap.Decode(normalized);

        Assert.NotNull(decoded);
        Assert.Equal(40, decoded.Width);
        Assert.Equal(80, decoded.Height);
        Assert.True(decoded.GetPixel(20, 10).Red > decoded.GetPixel(20, 10).Blue);
        Assert.True(decoded.GetPixel(20, 70).Blue > decoded.GetPixel(20, 70).Red);
    }

    [Fact]
    public async Task queAlNormalizarUnAvatarConDimensionYCalidadPersonalizadasReduzcaAlTamanoPedido()
    {
        using var bitmap = new SKBitmap(1024, 512);
        bitmap.Erase(SKColors.Teal);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var source = new MemoryStream();
        png.SaveTo(source);
        source.Position = 0;

        var normalizer = new PlantImageNormalizer();
        await using var normalized = await normalizer.NormalizeAsync(source, 256, 75);
        using var normalizedCopy = new MemoryStream();
        await normalized.CopyToAsync(normalizedCopy);
        var normalizedBytes = normalizedCopy.ToArray();

        using var decoded = SKBitmap.Decode(normalizedBytes);
        Assert.NotNull(decoded);
        Assert.Equal(256, decoded.Width);
        Assert.Equal(128, decoded.Height);
        Assert.Equal(new byte[] { 0xFF, 0xD8, 0xFF }, normalizedBytes[..3]);
    }

    private static byte[] AddExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] exifPayload =
        [
            0x45, 0x78, 0x69, 0x66, 0x00, 0x00,
            0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00,
            0x01, 0x00,
            0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00,
            (byte)orientation, (byte)(orientation >> 8), 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00
        ];
        var app1Segment = new byte[exifPayload.Length + 4];
        app1Segment[0] = 0xFF;
        app1Segment[1] = 0xE1;
        var segmentLength = exifPayload.Length + 2;
        app1Segment[2] = (byte)(segmentLength >> 8);
        app1Segment[3] = (byte)segmentLength;
        exifPayload.CopyTo(app1Segment, 4);

        var result = new byte[jpeg.Length + app1Segment.Length];
        jpeg.AsSpan(0, 2).CopyTo(result);
        app1Segment.CopyTo(result, 2);
        jpeg.AsSpan(2).CopyTo(result.AsSpan(2 + app1Segment.Length));
        return result;
    }
}
