using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIADbContext))]
[Migration("20261122050000_DevicePlantChannels")]
public partial class DevicePlantChannels : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE iot.device_plant_assignment ADD COLUMN channel integer NOT NULL DEFAULT 0;
            ALTER TABLE iot.device_plant_assignment ADD CONSTRAINT ck_assignment_channel CHECK (channel BETWEEN 0 AND 3);
            DROP INDEX iot.ux_device_active_assignment;
            CREATE UNIQUE INDEX ux_device_active_assignment ON iot.device_plant_assignment(device_id, channel) WHERE unassigned_at IS NULL;
            CREATE UNIQUE INDEX ux_plant_active_assignment ON iot.device_plant_assignment(plant_id) WHERE unassigned_at IS NULL;
            INSERT INTO iot.device_sensor (id, device_id, sensor_key, measurement_type, unit, enabled, created_at)
            SELECT gen_random_uuid(), d.id, 'soil_moisture_' || channel, 'soil_moisture', '%', true, now()
            FROM iot.device d CROSS JOIN generate_series(1, 4) channel
            ON CONFLICT (device_id, sensor_key) DO NOTHING;
            """);
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // A rollback would merge four positions and misattribute plants/history.
        throw new NotSupportedException("La reversión de asignaciones por canal requiere una migración de datos explícita.");
    }
}
