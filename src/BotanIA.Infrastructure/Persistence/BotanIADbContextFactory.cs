using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BotanIA.Infrastructure.Persistence;

public sealed class BotanIADbContextFactory : IDesignTimeDbContextFactory<BotanIADbContext>
{
    public BotanIADbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("BOTANIA_CONNECTION")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__BotanIA")
            ?? throw new InvalidOperationException(
                "Falta configurar la variable de entorno BOTANIA_CONNECTION o ConnectionStrings__BotanIA.");

        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new BotanIADbContext(options);
    }
}
