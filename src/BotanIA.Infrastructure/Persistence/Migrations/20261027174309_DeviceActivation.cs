using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

public partial class DeviceActivation : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE iot.device_pairing ADD COLUMN IF NOT EXISTS revoked_at timestamptz;
            ALTER TABLE iot.device_pairing ALTER COLUMN expires_at DROP NOT NULL;
            ALTER TABLE iot.device_pairing DROP CONSTRAINT IF EXISTS ck_pairing_dates;
            ALTER TABLE iot.device_pairing ADD CONSTRAINT ck_pairing_dates CHECK (
                (expires_at IS NULL OR expires_at > created_at)
                AND (consumed_at IS NULL OR consumed_at >= created_at)
                AND (revoked_at IS NULL OR revoked_at >= created_at)
            );
            -- Si el script antiguo emitio varios codigos pendientes, conservar solo el mas reciente.
            WITH ranked AS (
                SELECT id, row_number() OVER (PARTITION BY external_id ORDER BY created_at DESC, id DESC) AS position
                FROM iot.device_pairing WHERE consumed_at IS NULL AND revoked_at IS NULL
            )
            UPDATE iot.device_pairing p SET revoked_at = greatest(now(), p.created_at)
            FROM ranked r WHERE p.id = r.id AND r.position > 1;
            CREATE UNIQUE INDEX IF NOT EXISTS ux_device_activation_pending ON iot.device_pairing(external_id)
                WHERE consumed_at IS NULL AND revoked_at IS NULL;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("La reversion requiere revisar los codigos de activacion existentes para no invalidar etiquetas.");
}
