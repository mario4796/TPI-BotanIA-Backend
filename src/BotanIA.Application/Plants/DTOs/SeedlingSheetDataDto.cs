using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Plants.DTOs
{
    public sealed record SeedlingSheetDataDto(
    Guid Id,
    string Name,
    string? ScientificName,
    string Location,
    DateOnly SproutDate,
    string? ImageUrl,
    int? Moisture,
    string AcclimationStage // "cotyledons", "true_leaves" o "hardened_stem"
    );
}
