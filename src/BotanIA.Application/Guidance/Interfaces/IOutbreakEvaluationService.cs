using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IOutbreakEvaluationService
{
    Task<InfectionOutbreak?> EvaluateAfterDiagnosisAsync(
        Plant plant,
        Species? species,
        HealthAssessment assessment,
        CancellationToken cancellationToken = default);
}
