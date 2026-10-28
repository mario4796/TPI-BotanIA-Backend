-- Demo de compatibilidad por ambiente.
-- Usuario: 10e0defd-dda4-41d0-9967-3c07df272d29
-- Ubicacion: fd91f97f-9e2f-4c63-88a4-ed1a114afe2f
-- Ejecutar como un unico script en PostgreSQL.
BEGIN;

DO $$
BEGIN
  IF NOT EXISTS (
    SELECT 1
    FROM accounts.app_user
    WHERE id = '10e0defd-dda4-41d0-9967-3c07df272d29'
  ) THEN
    RAISE EXCEPTION 'No existe el usuario de prueba.';
  END IF;

  IF NOT EXISTS (
    SELECT 1
    FROM garden.location
    WHERE id = 'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f'
      AND owner_user_id = '10e0defd-dda4-41d0-9967-3c07df272d29'
      AND archived_at IS NULL
  ) THEN
    RAISE EXCEPTION 'La ubicacion no existe, esta archivada o no pertenece al usuario.';
  END IF;
END $$;

-- La entidad existe en el backend, pero algunas bases creadas con scripts
-- anteriores no tienen todavía esta tabla.
CREATE TABLE IF NOT EXISTS garden.plant_compatibility (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  species_a_id uuid NOT NULL REFERENCES garden.species(id) ON DELETE CASCADE,
  species_b_id uuid NOT NULL REFERENCES garden.species(id) ON DELETE CASCADE,
  relationship_type text NOT NULL,
  reason text NOT NULL,
  created_at timestamptz NOT NULL DEFAULT now(),
  CONSTRAINT ck_plant_compatibility_relationship_type
    CHECK (relationship_type IN ('sinergia', 'incompatible', 'neutral')),
  CONSTRAINT ck_plant_compatibility_distinct_species
    CHECK (species_a_id <> species_b_id)
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_plant_compatibility_species_pair
ON garden.plant_compatibility (
  LEAST(species_a_id, species_b_id),
  GREATEST(species_a_id, species_b_id)
);

-- Especies de la prueba.
-- Se reutiliza una especie existente por scientific_name. Esto es importante
-- porque la base puede tener un UUID distinto al de este script.
CREATE TEMP TABLE demo_species (
  code text PRIMARY KEY,
  species_id uuid NOT NULL
) ON COMMIT DROP;

DO $$
DECLARE
  item record;
  existing_id uuid;
  selected_id uuid;
BEGIN
  FOR item IN
    SELECT *
    FROM (VALUES
      ('tomate', 'Solanum lycopersicum', 'Tomate',
       '44444444-4444-4111-8111-444444444444'::uuid),
      ('albahaca', 'Ocimum basilicum', 'Albahaca',
       '55555555-5555-4111-8111-555555555555'::uuid),
      ('papa', 'Solanum tuberosum', 'Papa',
       '77777777-7777-4111-8111-777777777777'::uuid),
      ('lechuga', 'Lactuca sativa', 'Lechuga',
       '88888888-8888-4111-8111-888888888888'::uuid)
    ) AS values_table(code, scientific_name, common_name, desired_id)
  LOOP
    SELECT id
    INTO existing_id
    FROM garden.species
    WHERE lower(scientific_name) = lower(item.scientific_name)
    LIMIT 1;

    IF existing_id IS NOT NULL THEN
      selected_id := existing_id;
      UPDATE garden.species
      SET common_name = item.common_name,
          updated_at = now()
      WHERE id = selected_id;
    ELSE
      selected_id := item.desired_id;

      IF EXISTS (
        SELECT 1
        FROM garden.species
        WHERE id = selected_id
      ) THEN
        selected_id := gen_random_uuid();
      END IF;

      INSERT INTO garden.species (id, scientific_name, common_name)
      VALUES (selected_id, item.scientific_name, item.common_name);
    END IF;

    INSERT INTO demo_species (code, species_id)
    VALUES (item.code, selected_id);
  END LOOP;
END $$;

-- Reglas de compatibilidad del tomate.
DELETE FROM garden.plant_compatibility
WHERE id IN (
  'aaaaaaaa-aaaa-4111-8111-aaaaaaaaaaaa',
  'bbbbbbbb-bbbb-4111-8111-bbbbbbbbbbbb'
)
OR (
  (species_a_id = (SELECT species_id FROM demo_species WHERE code = 'tomate')
    AND species_b_id IN (
      (SELECT species_id FROM demo_species WHERE code = 'albahaca'),
      (SELECT species_id FROM demo_species WHERE code = 'papa')
    ))
  OR
  (species_b_id = (SELECT species_id FROM demo_species WHERE code = 'tomate')
    AND species_a_id IN (
      (SELECT species_id FROM demo_species WHERE code = 'albahaca'),
      (SELECT species_id FROM demo_species WHERE code = 'papa')
    ))
);

INSERT INTO garden.plant_compatibility
  (id, species_a_id, species_b_id, relationship_type, reason)
VALUES
  (
    'aaaaaaaa-aaaa-4111-8111-aaaaaaaaaaaa',
    (SELECT species_id FROM demo_species WHERE code = 'tomate'),
    (SELECT species_id FROM demo_species WHERE code = 'albahaca'),
    'sinergia',
    'La albahaca ayuda a repeler plagas del tomate.'
  ),
  (
    'bbbbbbbb-bbbb-4111-8111-bbbbbbbbbbbb',
    (SELECT species_id FROM demo_species WHERE code = 'tomate'),
    (SELECT species_id FROM demo_species WHERE code = 'papa'),
    'incompatible',
    'Compiten por nutrientes y pueden compartir enfermedades fungicas.'
  )
ON CONFLICT (id) DO UPDATE
SET species_a_id = EXCLUDED.species_a_id,
    species_b_id = EXCLUDED.species_b_id,
    relationship_type = EXCLUDED.relationship_type,
    reason = EXCLUDED.reason;

-- Plantas de prueba primero, para liberar las areas antes de recrearlas.
DELETE FROM garden.plant
WHERE id IN (
  '66666666-6666-4111-8111-666666666666',
  '99999999-9999-4111-8111-999999999999',
  '00000000-0000-4111-8111-000000000000'
);

-- Areas de la ubicacion. Se eliminan por ID y nombre para permitir reejecutar.
DELETE FROM garden.location_area
WHERE location_id = 'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f'
  AND (
    id IN (
      '11111111-1111-4111-8111-111111111111',
      '22222222-2222-4111-8111-222222222222',
      '33333333-3333-4111-8111-333333333333'
    )
    OR lower(name) IN (
      lower('Patio - Sinergia'),
      lower('Balcon - Conflicto'),
      lower('Living - Neutral')
    )
  );

INSERT INTO garden.location_area
  (id, location_id, name, area_type, exposure)
VALUES
  (
    '11111111-1111-4111-8111-111111111111',
    'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f',
    'Patio - Sinergia',
    'patio',
    'outdoor'
  ),
  (
    '22222222-2222-4111-8111-222222222222',
    'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f',
    'Balcon - Conflicto',
    'balcony',
    'outdoor'
  ),
  (
    '33333333-3333-4111-8111-333333333333',
    'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f',
    'Living - Neutral',
    'indoor',
    'indoor'
  );

-- Albahaca en Patio => sinergia; papa en Balcon => incompatible;
-- lechuga en Living => neutralidad.
INSERT INTO garden.plant
  (id, owner_user_id, species_id, location_id, location_area_id, name, lifecycle_stage)
VALUES
  (
    '66666666-6666-4111-8111-666666666666',
    '10e0defd-dda4-41d0-9967-3c07df272d29',
    (SELECT species_id FROM demo_species WHERE code = 'albahaca'),
    'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f',
    '11111111-1111-4111-8111-111111111111',
    'Albahaca companera',
    'mature'
  ),
  (
    '99999999-9999-4111-8111-999999999999',
    '10e0defd-dda4-41d0-9967-3c07df272d29',
    (SELECT species_id FROM demo_species WHERE code = 'papa'),
    'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f',
    '22222222-2222-4111-8111-222222222222',
    'Papa conflictiva',
    'mature'
  ),
  (
    '00000000-0000-4111-8111-000000000000',
    '10e0defd-dda4-41d0-9967-3c07df272d29',
    (SELECT species_id FROM demo_species WHERE code = 'lechuga'),
    'fd91f97f-9e2f-4c63-88a4-ed1a114afe2f',
    '33333333-3333-4111-8111-333333333333',
    'Lechuga neutral',
    'mature'
  );

COMMIT;
