using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BotanIA.Application.Plants.DTOs;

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

public sealed record CaregiverPlantDto(
    Guid Id,
    string Name,
    string? ScientificName,
    string? Category,
    string? Image,
    string? NextWatering,
    decimal? Moisture,
    string Status,
    string LifecycleStage,
    IReadOnlyList<PlantTaskListItemDto> Tasks
);

public sealed record CaregiverAreaDto(
    Guid Id,
    Guid LocationId,
    string Name,
    string? AreaType,
    string? Exposure,
    IReadOnlyList<CaregiverPlantDto> Plants
);

public sealed class CaregiverCareRequest
{
    public Guid? TaskId { get; set; }
    public string? Notes { get; set; }
}
