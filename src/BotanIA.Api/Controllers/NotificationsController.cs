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

        var notifications = await (
            from n in _db.Notifications
            where n.UserId == userId && n.ResolvedAt == null
            // 1. Unimos con la tabla de Plantas
            join p in _db.Plants on n.TargetId equals p.Id into plantGroup
            from plant in plantGroup.DefaultIfEmpty()
            orderby n.Priority == "urgent" descending, n.CreatedAt descending
            select new
            {
                n.Id,
                n.Title,
                n.Body,
                n.Priority,
                n.Icon,
                n.TargetId,
                n.SourceType,
                n.CreatedAt,
                PlantName = plant != null ? plant.Name : null,

                // 2. Subconsulta: Buscamos el StorageKey de la foto más reciente de esta planta
                ImageUrl = plant != null
                    ? _db.Set<PlantPhoto>() // O _db.PlantPhotos si tenés el DbSet expuesto
                        .Where(photo => photo.PlantId == plant.Id)
                        .OrderByDescending(photo => photo.CreatedAt)
                        .Select(photo => photo.StorageKey)
                        .FirstOrDefault()
                    : null
            }
        ).ToListAsync(ct);

        return Ok(notifications);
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