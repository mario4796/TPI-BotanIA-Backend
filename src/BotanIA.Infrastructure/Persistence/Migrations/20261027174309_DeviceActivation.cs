using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

public partial class DeviceActivation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        using var stream = typeof(DeviceActivation).Assembly.GetManifestResourceStream("DeviceActivation.sql")
            ?? throw new InvalidOperationException("Falta el recurso DeviceActivation.sql.");
        using var reader = new StreamReader(stream);
        migrationBuilder.Sql(reader.ReadToEnd());
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("La reversion requiere revisar los codigos de activacion existentes para no invalidar etiquetas.");
}
