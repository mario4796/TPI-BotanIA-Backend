using BotanIA.Application.Store.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Store;

public sealed class OrderRepository : IOrderRepository
{
    private readonly BotanIADbContext _dbContext;

    public OrderRepository(BotanIADbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Mantiene el tracking activo para que el Webhook pueda cambiar Status a "approved"
    // y asignar MpPaymentId sin tener que llamar a Update().
    public async Task<Order?> GetByIdWithItemsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Set<Order>()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Set<Order>()
            .AsNoTracking()
            .Include(o => o.Items)
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    // Ideal para el panel del Admin (permite filtrar por estado: "approved", "shipped", etc.)
    public async Task<IReadOnlyList<Order>> GetAllAsync(
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Set<Order>()
            .AsNoTracking()
            .Include(o => o.Items)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(o => o.Status == status);
        }

        return await query
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Order order, CancellationToken cancellationToken = default)
    {
        await _dbContext.Set<Order>().AddAsync(order, cancellationToken);
    }
}