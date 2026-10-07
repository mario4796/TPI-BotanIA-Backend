using BotanIA.Application.Users;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories;

public sealed class AppUserRepository : IAppUserRepository
{
    private readonly BotanIADbContext _db;

    public AppUserRepository(BotanIADbContext db) => _db = db;

    public Task<AppUser?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Users.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(AppUser user, CancellationToken cancellationToken = default)
        => await _db.Users.AddAsync(user, cancellationToken);
}
