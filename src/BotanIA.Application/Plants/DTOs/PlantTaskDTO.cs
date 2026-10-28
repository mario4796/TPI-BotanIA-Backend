using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Plants.DTOs
{
    public sealed record CreatePlantTaskCommand(
    string ActionType,
    string Title,
    string? Instructions,
    DateTimeOffset DueAt);
    public sealed record PlantTaskDto(
        Guid Id,
        Guid PlantId,
        string ActionType,
        string Title,
        string? Instructions,
        string Status,
        DateTimeOffset? DueAt);
    public sealed record PlantTaskListItemDto(
        Guid Id,
        Guid PlantId,
        string PlantName,
        string ActionType,
        string Title,
        string? Instructions,
        string Status,
        DateTimeOffset? DueAt);
    public sealed record WateringResultDto(
        bool Watered,
        Guid? TaskId,
        string? TaskStatus,
        DateTimeOffset CheckedAt);
}
