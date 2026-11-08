-- Agrega el perfil base de riego a una base BotanIA ya existente.
-- Es idempotente y no reemplaza valores de especies que ya tengan datos.

BEGIN;

ALTER TABLE garden.species
    ADD COLUMN IF NOT EXISTS base_watering_interval_hours integer,
    ADD COLUMN IF NOT EXISTS watering_demand text,
    ADD COLUMN IF NOT EXISTS watering_criterion text;

ALTER TABLE garden.plant
    ADD COLUMN IF NOT EXISTS calculated_watering_interval_hours integer,
    ADD COLUMN IF NOT EXISTS watering_source text NOT NULL DEFAULT 'catalog';

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ck_species_base_watering_interval'
          AND connamespace = 'garden'::regnamespace
    ) THEN
        ALTER TABLE garden.species
            ADD CONSTRAINT ck_species_base_watering_interval
            CHECK (
                base_watering_interval_hours IS NULL
                OR base_watering_interval_hours > 0
            );
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ck_species_watering_demand'
          AND connamespace = 'garden'::regnamespace
    ) THEN
        ALTER TABLE garden.species
            ADD CONSTRAINT ck_species_watering_demand
            CHECK (
                watering_demand IS NULL
                OR watering_demand IN ('low', 'medium', 'high', 'unknown')
            );
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ck_plant_watering_interval'
          AND connamespace = 'garden'::regnamespace
    ) THEN
        ALTER TABLE garden.plant
            ADD CONSTRAINT ck_plant_watering_interval
            CHECK (
                calculated_watering_interval_hours IS NULL
                OR calculated_watering_interval_hours > 0
            );
    END IF;

    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ck_plant_watering_source'
          AND connamespace = 'garden'::regnamespace
    ) THEN
        ALTER TABLE garden.plant
            ADD CONSTRAINT ck_plant_watering_source
            CHECK (watering_source IN ('catalog', 'fallback', 'sensor', 'user'));
    END IF;
END $$;

UPDATE garden.species
SET base_watering_interval_hours = COALESCE(
        base_watering_interval_hours,
        CASE category
            WHEN 'vegetable' THEN 48
            WHEN 'aromatic' THEN 36
            WHEN 'fruit' THEN 72
            WHEN 'flower' THEN 72
            WHEN 'indoor' THEN 120
            WHEN 'succulent' THEN 240
            ELSE 48
        END
    ),
    watering_demand = COALESCE(watering_demand, 'unknown'),
    watering_criterion = COALESCE(
        NULLIF(btrim(watering_criterion), ''),
        'Comprobar la humedad del sustrato antes de regar.'
    )
WHERE base_watering_interval_hours IS NULL
   OR watering_demand IS NULL
   OR watering_criterion IS NULL
   OR btrim(watering_criterion) = '';

COMMIT;
