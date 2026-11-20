using System;
using System.ComponentModel.DataAnnotations;

namespace BotanIA.Application.TravelMode.DTOs;

public sealed class StartTravelModeRequest
{
    [Required(ErrorMessage = "El identificador del domicilio es requerido.")]
    public Guid LocationId { get; set; }

    [Range(1, 365, ErrorMessage = "La cantidad de días debe ser mayor a 0.")]
    public int Days { get; set; }
}

public sealed record TravelModeDto(
    Guid Id,
    Guid LocationId,
    string Token,
    string Link,
    DateTimeOffset StartedAt,
    DateTimeOffset EndsAt,
    DateTimeOffset? RevokedAt,
    bool IsActive
)
{
    public string ShareLink => Link;
}
