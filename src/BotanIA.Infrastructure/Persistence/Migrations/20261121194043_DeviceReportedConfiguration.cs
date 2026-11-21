using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIADbContext))]
[Migration("20261121194043_DeviceReportedConfiguration")]
public partial class DeviceReportedConfiguration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "reported_configuration", schema: "iot", table: "device",
            type: "jsonb", nullable: true);
        migrationBuilder.AddColumn<DateTimeOffset>(name: "configuration_received_at", schema: "iot", table: "device",
            type: "timestamp with time zone", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "reported_configuration", schema: "iot", table: "device");
        migrationBuilder.DropColumn(name: "configuration_received_at", schema: "iot", table: "device");
    }
}
