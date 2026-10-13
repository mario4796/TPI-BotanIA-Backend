using BotanIA.Application.Plants;

namespace BotanIA.Infrastructure.PlantAnalysis;

public sealed class LocalPlantPhotoStorage(string rootPath) : IPlantPhotoStorage
{
    public async Task<string> SaveAsync(
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var extension = contentType switch
        {
            "image/jpeg" => ".jpg",
            "image/png" => ".png",
            "image/webp" => ".webp",
            _ => throw new ArgumentException("El formato de imagen no está permitido.", nameof(contentType))
        };

        Directory.CreateDirectory(rootPath);
        var storageKey = $"{Guid.NewGuid():N}{extension}";
        var destinationPath = Path.Combine(rootPath, storageKey);
        var temporaryPath = Path.Combine(rootPath, $"{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var destination = new FileStream(
            temporaryPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 81920,
            useAsync: true))
            {
                await content.CopyToAsync(destination, cancellationToken);
            }

            File.Move(temporaryPath, destinationPath);
            return storageKey;
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Path.GetFileName(storageKey) != storageKey
            || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(storageKey), "N", out _)
            || Path.GetExtension(storageKey) is not (".jpg" or ".png" or ".webp"))
        {
            throw new FileNotFoundException("No se encontró la imagen solicitada.");
        }

        Stream stream = new FileStream(
            Path.Combine(rootPath, storageKey),
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Path.GetFileName(storageKey) == storageKey
            && Guid.TryParseExact(Path.GetFileNameWithoutExtension(storageKey), "N", out _))
        {
            var path = Path.Combine(rootPath, storageKey);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        return Task.CompletedTask;
    }
}
