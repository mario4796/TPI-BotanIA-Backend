using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly BotanIADbContext _db;

    public NotificationsController(BotanIADbContext db)
    {
        _db = db;
    }

    private Guid GetCurrentUserId()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(userIdStr, out var userId))
            throw new UnauthorizedAccessException("Usuario no autenticado.");
        return userId;
    }

    /// <summary>Obtiene todas las notificaciones activas del usuario.</summary>
    [HttpGet]
    public async Task<IActionResult> GetActiveNotifications(CancellationToken ct)
    {
        var userId = GetCurrentUserId();

        // 1. Consulta a la base de datos (Traemos el objeto Photo completo, tal como te funciona)
        var rawNotifications = await (
            from n in _db.Notifications
            where n.UserId == userId && n.ResolvedAt == null

            join p in _db.Plants on n.TargetId equals p.Id into plantGroup
            from plant in plantGroup.DefaultIfEmpty()

            orderby n.Priority == "urgent" descending, n.CreatedAt descending
            select new
            {
                Notification = n,
                PlantName = plant != null ? plant.Name : null,
                // Aplicamos tu bloque de código exacto:
                Photo = plant != null ? _db.PlantPhotos
                    .Where(p => p.PlantId == plant.Id)
                    .OrderByDescending(p => p.CapturedAt ?? p.CreatedAt)
                    .FirstOrDefault() : null
            }
        ).ToListAsync(ct);

        // 2. Mapeo en memoria (Acá extraemos el StorageKey y lo pasamos por nuestro Resolver)
        var notifications = rawNotifications.Select(r => new
        {
            Id = r.Notification.Id,
            Title = r.Notification.Title,
            Body = r.Notification.Body,
            Priority = r.Notification.Priority,
            Icon = r.Notification.Icon,
            TargetId = r.Notification.TargetId,
            SourceType = r.Notification.SourceType,
            CreatedAt = r.Notification.CreatedAt,
            PlantName = r.PlantName,

            // Si hay foto, armamos la URL completa (local o Cloudinary). Si no, devuelve null.
            ImageUrl = ResolveImageUrl(r.Photo?.StorageKey)
        });

        return Ok(notifications);
    }

    private string ResolveImageUrl(string storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            return null;

        // CASO 1: Si ya es una URL completa (ej: cuando migres y Cloudinary devuelva "https://res.cloudinary.com/...")
        if (storageKey.StartsWith("http://") || storageKey.StartsWith("https://"))
        {
            return storageKey;
        }

        // CASO 2: Es un archivo local viejo o actual (ej: "0921057d-..." o "13ac790...jpg")
        var extension = storageKey.EndsWith(".jpg") ? "" : ".jpg";

        // Idealmente sacarías esto de appsettings.json, pero por ahora lo dejamos así:
        var baseUrl = "https://localhost:7031/api/plants/photos/";

        return $"{baseUrl}{storageKey}{extension}";
    }


    /// <summary>Marca la notificación como completada/resuelta.</summary>
    [HttpPatch("{id:guid}/resolve")]
    public async Task<IActionResult> ResolveNotification(Guid id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();

        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id, ct);

        if (notification == null || notification.UserId != userId)
        {
            return NotFound(new { Message = "Notificación no encontrada." });
        }

        notification.ResolvedAt = DateTimeOffset.UtcNow;
        notification.ReadAt = notification.ReadAt ?? DateTimeOffset.UtcNow;

        // Si la notificación era por una tarea (riego), la marcamos completada en PlantTasks
        if (notification.SourceType == "task")
        {
            var task = await _db.PlantTasks.FirstOrDefaultAsync(t => t.Id == notification.SourceId, ct);
            if (task != null && task.Status == "pending")
            {
                task.Status = "completed";
                task.CompletedAt = DateTimeOffset.UtcNow;
                task.UpdatedAt = DateTimeOffset.UtcNow;
            }
        }

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}