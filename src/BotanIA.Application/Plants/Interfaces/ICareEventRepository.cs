using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface ICareEventRepository //El cuidado que ya ocurrió se guarda desde el caso de uso de la planta, aunque a veces lo haya disparado un comando del dispositivo.
{
    Task<CareEvent?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(CareEvent careEvent, CancellationToken cancellationToken = default);
}