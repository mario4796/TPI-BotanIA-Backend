using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BotanIA.Infrastructure.Persistence;

public sealed class BotanIADbContextFactory : IDesignTimeDbContextFactory<BotanIADbContext>
{
    public BotanIADbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("BOTANIA_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=botania;Username=botania;Password=EXAMPLE_LOCAL_DATABASE_PASSWORD";

        var options = new DbContextOptionsBuilder<BotanIADbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

        return new BotanIADbContext(options);
    }
}
