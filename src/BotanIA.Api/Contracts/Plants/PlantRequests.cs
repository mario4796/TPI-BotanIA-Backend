using Microsoft.AspNetCore.Http;

namespace BotanIA.Api.Contracts.Plants;

public class UploadSeedlingPhotoRequest
{
    public IFormFile? Photo { get; set; }
}

public class PlantDiagnosisPhotoRequest
{
    public IFormFile? Photo { get; set; }
}

public class CreatePlantFormRequest
{
    public Guid? OwnerUserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string CommonName { get; set; } = string.Empty;
    public string? ScientificName { get; set; }
    public string? Category { get; set; }
    public string LifecycleStage { get; set; } = "juvenile";
    public string? Environment { get; set; }
    public string? PotType { get; set; }
    public decimal? PotVolumeLiters { get; set; }
    public DateOnly? AcquiredAt { get; set; }
    public string? Notes { get; set; }
    public Guid LocationId { get; set; }
    public Guid? LocationAreaId { get; set; }
    public string? LocationName { get; set; }
    public IFormFile? Photo { get; set; }
    public string? IdentificationResult { get; set; }
}

public class AnalyzePlantFormRequest
{
    public IFormFile? Photo { get; set; }
    public string? SuggestedName { get; set; }
}

public class CompletePlantSheetRequest
{
    public string? CommonName { get; set; }
    public string? ScientificName { get; set; }
}

public class CreateSeedRequest
{
    public string? CommonName { get; set; }
    public string? ScientificName { get; set; }
    public Guid LocationId { get; set; }
    public Guid? LocationAreaId { get; set; }
    public string? LocationName { get; set; }
    public string? Environment { get; set; }
    public string? PotType { get; set; }
    public string? ImageUrl { get; set; }
    public DateOnly? AcquiredAt { get; set; }
    public string? Notes { get; set; }
    public int Quantity { get; set; } = 1;
}

public class CreateTaskRequest
{
    public string? ActionType { get; set; }
    public string? Title { get; set; }
    public string? Instructions { get; set; }
    public DateTimeOffset? DueAt { get; set; }
}

public class WateringRequest
{
    public Guid? TaskId { get; set; }
    public bool Watered { get; set; }
    public decimal? Amount { get; set; }
    public string? Unit { get; set; }
    public string? Notes { get; set; }
}

public class SetMilestoneRequest
{
    public bool Completed { get; set; }
}
