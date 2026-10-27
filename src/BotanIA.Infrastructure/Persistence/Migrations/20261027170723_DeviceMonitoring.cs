using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

/// <summary>Incremental sobre el esquema SQL vigente; no reconstruye la cadena historica.</summary>
public partial class DeviceMonitoring : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(DeviceMonitoring).Assembly.GetManifestResourceStream("DeviceMonitoring.sql")
            ?? throw new InvalidOperationException("Falta el recurso de migracion DeviceMonitoring.sql.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd());
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Esta migracion adopta un esquema creado por SQL. La reversion requiere un script revisado para esa base, conservando las lecturas.");
}
