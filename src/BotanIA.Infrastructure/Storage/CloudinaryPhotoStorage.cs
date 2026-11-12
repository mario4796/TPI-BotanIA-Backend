using BotanIA.Application.Interfaces;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;

namespace BotanIA.Infrastructure.Storage;

public sealed class CloudinaryPhotoStorage : IPlantPhotoStorage
{
    private readonly Cloudinary _cloudinary;

    // HttpClient estático para evitar agotar los sockets (Best practice en .NET)
    private static readonly HttpClient HttpClient = new();

    public CloudinaryPhotoStorage(IConfiguration config)
    {
        var cloudName = config["Cloudinary:CloudName"];
        var apiKey = config["Cloudinary:ApiKey"];
        var apiSecret = config["Cloudinary:ApiSecret"];
        if (string.IsNullOrWhiteSpace(cloudName)
            || string.IsNullOrWhiteSpace(apiKey)
            || string.IsNullOrWhiteSpace(apiSecret))
        {
            throw new InvalidOperationException(
                "Falta configurar Cloudinary:CloudName, Cloudinary:ApiKey o Cloudinary:ApiSecret.");
        }

        var account = new Account(
            cloudName,
            apiKey,
            apiSecret
        );
        _cloudinary = new Cloudinary(account);
    }

    public async Task<string> SaveAsync(Stream content, string contentType, CancellationToken cancellationToken = default)
    {
        var uniqueFileName = Guid.NewGuid().ToString();

        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(uniqueFileName, content),
            Folder = "botania_fotos", // Carpeta en tu nube
            Format = contentType.Split('/').LastOrDefault() ?? "jpg"
        };

        var uploadResult = await _cloudinary.UploadAsync(uploadParams, cancellationToken);

        if (uploadResult.Error != null)
        {
            throw new InvalidOperationException($"Error al subir imagen a Cloudinary: {uploadResult.Error.Message}");
        }

        // Devolvemos la URL pública entera (ej: https://res.cloudinary.com/...)
        return uploadResult.SecureUrl.ToString();
    }

    public async Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        var normalizedStorageKey = storageKey?.Trim();
        if (!Uri.TryCreate(normalizedStorageKey, UriKind.Absolute, out var imageUri)
            || imageUri.Scheme is not ("http" or "https"))
        {
            throw new FileNotFoundException(
                $"La imagen '{storageKey}' no tiene una URL absoluta válida de Cloudinary.");
        }

        using var response = await HttpClient.GetAsync(
            imageUri,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new FileNotFoundException($"No se pudo acceder a la imagen en Cloudinary: {storageKey}");
        }

        var memoryStream = new MemoryStream();
        await response.Content.CopyToAsync(memoryStream, cancellationToken);
        memoryStream.Position = 0; // Reseteamos el puntero para que quien lo lea empiece desde el byte 0

        return memoryStream;
    }

    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {

        if (!storageKey.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Extraemos el Public ID de la URL de Cloudinary
        var publicId = ExtractPublicIdFromUrl(storageKey);

        if (string.IsNullOrEmpty(publicId)) return;

        var deleteParams = new DeletionParams(publicId);
        await _cloudinary.DestroyAsync(deleteParams);
    }

    /// <summary>
    /// Cloudinary URLs tienen el formato: https://res.cloudinary.com/demo/image/upload/v12345/botania_fotos/archivo.jpg
    /// Este Regex extrae solo "botania_fotos/archivo" (el Public ID necesario para borrar).
    /// </summary>
    private static string ExtractPublicIdFromUrl(string url)
    {
        var match = Regex.Match(url, @"/upload/(?:v\d+/)?(.+)\.[a-zA-Z0-9]+$");
        return match.Success ? match.Groups[1].Value : string.Empty;
    }
}