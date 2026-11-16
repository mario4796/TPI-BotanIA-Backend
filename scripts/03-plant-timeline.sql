-- ============================================================================
-- Migración incremental: historial de planta (línea de tiempo)
-- Ejecutar sobre una base ya existente, local o Neon. No recrea el esquema.
-- ============================================================================

BEGIN;

ALTER TABLE guidance.health_assessment
    ADD COLUMN IF NOT EXISTS photo_id uuid REFERENCES garden.plant_photo(id) ON DELETE SET NULL,
    ADD COLUMN IF NOT EXISTS condition_label varchar(80),
    ADD COLUMN IF NOT EXISTS trigger_code varchar(32),
    ADD COLUMN IF NOT EXISTS soil_moisture numeric(5,2),
    ADD COLUMN IF NOT EXISTS light_percent numeric(5,2),
    ADD COLUMN IF NOT EXISTS temperature_c numeric(5,2);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint
        WHERE conname = 'ck_health_assessment_trigger'
    ) THEN
        ALTER TABLE guidance.health_assessment
            ADD CONSTRAINT ck_health_assessment_trigger CHECK (
                trigger_code IS NULL
                OR trigger_code IN ('registration', 'sensor', 'photo_diagnosis')
            );
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_health_assessment_photo_id
    ON guidance.health_assessment(photo_id);

CREATE UNIQUE INDEX IF NOT EXISTS ux_health_assessment_registration
    ON guidance.health_assessment(plant_id)
    WHERE trigger_code = 'registration';

CREATE TABLE IF NOT EXISTS garden.plant_observation (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id) ON DELETE CASCADE,
    health_assessment_id uuid NOT NULL REFERENCES guidance.health_assessment(id) ON DELETE CASCADE,
    author_user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE RESTRICT,
    note varchar(500) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_plant_observation_note CHECK (btrim(note) <> '')
);

CREATE INDEX IF NOT EXISTS ix_plant_observation_assessment_time
    ON garden.plant_observation(health_assessment_id, created_at);

CREATE INDEX IF NOT EXISTS ix_plant_observation_author_user_id
    ON garden.plant_observation(author_user_id);

CREATE INDEX IF NOT EXISTS ix_plant_observation_plant_id
    ON garden.plant_observation(plant_id);

COMMIT;
