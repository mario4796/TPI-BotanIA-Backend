using BotanIA.Domain.Entities;

namespace BotanIA.Application.Guidance.Interfaces;

public interface IHealthAssessmentRepository
{
    Task<HealthAssessment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(HealthAssessment assessment, CancellationToken cancellationToken = default);
}