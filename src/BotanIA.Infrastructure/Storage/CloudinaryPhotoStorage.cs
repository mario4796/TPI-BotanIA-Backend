using BotanIA.Application.Interfaces;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using Microsoft.Extensions.Configuration;
using Npgsql.BackendMessages;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace BotanIA.Infrastructure.Storage;

public class CloudinaryPhotoStorage : IPlantPhotoStorage
{
    private readonly Cloudinary _cloudinary;

    // HttpClient estático para evitar agotar los sockets (Best practice en .NET)
    private static readonly HttpClient _httpClient = new HttpClient();

    public CloudinaryPhotoStorage(IConfiguration config)
    {
        var account = new Account(
            config["Cloudinary:CloudName"],
            config["Cloudinary:ApiKey"],
            config["Cloudinary:ApiSecret"]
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

        // este if es provisorio, por si tenemos plantas cargadas con imagenes en el backend , sin este if tira excepcion xq no esta en cloudinary la imagen 
        if (!storageKey.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            // ACÁ HAY DOS OPCIONES:

            // Opción A: Si todos tienen en su compu una imagen por defecto, podemos devolver un MemoryStream vacío
            // para que no pinche, o intentar leer un archivo de los assets de la API.
             return new MemoryStream(); 

            // Opción B (Mejor): Tiramos un FileNotFoundException controlado para que tu Controlador 
            // (el catch de GetPhoto) lo ataje elegantemente y devuelva un 404, 
            // haciendo que Angular cargue la imagen por defecto del frontend.
            //throw new FileNotFoundException($"La imagen vieja no está en Cloudinary: {storageKey}");
        }
        // En nuestra arquitectura, storageKey es la URL de Cloudinary.
        // Descargamos la imagen a la memoria RAM.
        var response = await _httpClient.GetAsync(storageKey, HttpCompletionOption.ResponseHeadersRead, cancellationToken);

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

        // Si no es una URL de internet, ignoramos el borrado en Cloudinary PROVISORIO EL IF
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