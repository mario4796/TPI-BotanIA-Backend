using System;
using System.Collections.Generic;
using System.Text;

namespace BotanIA.Application.Plants.DTOs
{
    public record SeedlingSheetDataDto(
      Guid Id,
      string Name,
      string ScientificName,
      string Location,
      DateOnly SproutDate,
      string? ImageUrl,
      int? Moisture,
      string AcclimationStage,
      IReadOnlyList<CalendarioItemDto> Calendario,
      SeedlingDevelopmentDto DesarrolloSeedling
  );
}
