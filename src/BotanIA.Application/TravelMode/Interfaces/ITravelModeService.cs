using System;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Application.TravelMode.DTOs;
using TravelMode = global::BotanIA.Domain.Entities.TravelMode;

namespace BotanIA.Application.TravelMode.Interfaces;

using TravelMode = global::BotanIA.Domain.Entities.TravelMode;

public interface ITravelModeService
{
    Task<TravelModeDto> StartAsync(Guid userId, Guid locationId, int days, CancellationToken ct = default);

    Task<TravelModeDto?> GetActiveAsync(Guid userId, Guid locationId, CancellationToken ct = default);

    Task CancelAsync(Guid userId, Guid travelModeId, CancellationToken ct = default);

    Task<TravelMode> ValidateTokenAsync(string token, CancellationToken ct = default);
}
