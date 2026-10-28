using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace BotanIA.Infrastructure.Persistence.Migrations;

/// <summary>Incremental sobre el esquema SQL vigente; no reconstruye la cadena historica.</summary>
public partial class DeviceMonitoring : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF to_regclass('iot.device_sensor') IS NULL
                   OR to_regclass('iot.device_plant_assignment') IS NULL
                   OR to_regclass('iot.device_command') IS NULL
                   OR to_regclass('iot.device_command_event') IS NULL
                   OR NOT EXISTS (SELECT 1 FROM information_schema.columns WHERE table_schema='iot' AND table_name='device' AND column_name='location_id') THEN
                    RAISE EXCEPTION 'Se requiere el esquema SQL vigente de BotanIA; las migraciones historicas no son una base compatible. No se aplicaron cambios.';
                END IF;
            END $$;

            ALTER TABLE iot.device ADD COLUMN IF NOT EXISTS current_boot_id uuid;
            ALTER TABLE iot.device ADD COLUMN IF NOT EXISTS last_telemetry_observed_at timestamptz;

            CREATE TABLE IF NOT EXISTS iot.device_pairing (
                id uuid CONSTRAINT pk_device_pairing PRIMARY KEY,
                external_id text NOT NULL,
                code_hash text NOT NULL,
                created_at timestamptz NOT NULL,
                expires_at timestamptz NOT NULL,
                consumed_at timestamptz,
                CONSTRAINT ck_pairing_dates CHECK (expires_at > created_at AND (consumed_at IS NULL OR consumed_at >= created_at)),
                CONSTRAINT ck_pairing_hash CHECK (code_hash ~ '^[0-9a-f]{64}$'),
                CONSTRAINT ck_pairing_external_id CHECK (external_id ~ '^[A-Za-z0-9_-]{1,64}$')
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ux_pairing_hash ON iot.device_pairing(code_hash);
            CREATE INDEX IF NOT EXISTS ix_pairing_expiration ON iot.device_pairing(expires_at);

            CREATE TABLE IF NOT EXISTS iot.device_telemetry_message (
                id bigint GENERATED ALWAYS AS IDENTITY CONSTRAINT pk_device_telemetry_message PRIMARY KEY,
                device_id uuid NOT NULL CONSTRAINT fk_device_telemetry_message_device_device_id REFERENCES iot.device(id) ON DELETE RESTRICT,
                boot_id uuid NOT NULL,
                sequence bigint NOT NULL,
                observed_at timestamptz NOT NULL,
                received_at timestamptz NOT NULL,
                rssi integer,
                CONSTRAINT ck_telemetry_sequence CHECK (sequence >= 0),
                CONSTRAINT ck_telemetry_rssi CHECK (rssi IS NULL OR rssi BETWEEN -127 AND 0)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS ux_telemetry_message_identity ON iot.device_telemetry_message(device_id, boot_id, sequence);
            CREATE INDEX IF NOT EXISTS ix_telemetry_latest ON iot.device_telemetry_message(device_id, observed_at DESC, id DESC);

            ALTER TABLE iot.sensor_reading ADD COLUMN IF NOT EXISTS telemetry_message_id bigint;
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname='fk_sensor_reading_telemetry_message' AND conrelid='iot.sensor_reading'::regclass) THEN
                    ALTER TABLE iot.sensor_reading ADD CONSTRAINT fk_sensor_reading_telemetry_message
                        FOREIGN KEY (telemetry_message_id) REFERENCES iot.device_telemetry_message(id) ON DELETE RESTRICT;
                END IF;
            END $$;
            CREATE INDEX IF NOT EXISTS ix_sensor_reading_message ON iot.sensor_reading(telemetry_message_id);
            CREATE INDEX IF NOT EXISTS ix_sensor_reading_latest ON iot.sensor_reading(device_sensor_id, observed_at DESC, id DESC);
            CREATE INDEX IF NOT EXISTS ix_device_online_last_seen ON iot.device(last_seen_at)
                WHERE retired_at IS NULL AND status = 'online';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Esta migracion adopta un esquema creado por SQL. La reversion requiere un script revisado para esa base, conservando las lecturas.");
}
