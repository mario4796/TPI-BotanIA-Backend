using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace BotanIA.Domain.Entities;

[Table("plant_compatibility", Schema = "garden")]
public class PlantCompatibility
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SpeciesA_Id { get; set; }
    public Guid SpeciesB_Id { get; set; }
    public string RelationshipType { get; set; } = null!;
    public string Reason { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
