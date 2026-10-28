-- Demo de compatibilidad por ambiente para el usuario de prueba.
-- Ejecutar en PostgreSQL con el esquema garden seleccionado.
BEGIN;

DO $$
BEGIN
  IF NOT EXISTS (
    SELECT 1
    FROM accounts.app_user
    WHERE id = '073c2d6b-d555-4fb0-89d8-24a6c68265ff'
  ) THEN
    RAISE EXCEPTION 'No existe el usuario de prueba.';
  END IF;

  IF NOT EXISTS (
    SELECT 1
    FROM garden.location
    WHERE id = 'e0d4222e-8868-4409-8c50-7f4732a55d8c'
      AND owner_user_id = '073c2d6b-d555-4fb0-89d8-24a6c68265ff'
  ) THEN
    RAISE EXCEPTION 'La ubicación casa no existe o no pertenece al usuario.';
  END IF;
END $$;

INSERT INTO garden.species (id, scientific_name, common_name)
VALUES
  ('44444444-4444-4111-8111-444444444444', 'Solanum lycopersicum', 'Tomate'),
  ('55555555-5555-4111-8111-555555555555', 'Ocimum basilicum', 'Albahaca'),
  ('77777777-7777-4111-8111-777777777777', 'Solanum tuberosum', 'Papa'),
  ('88888888-8888-4111-8111-888888888888', 'Lactuca sativa', 'Lechuga')
ON CONFLICT (id) DO UPDATE
SET scientific_name = EXCLUDED.scientific_name,
    common_name = EXCLUDED.common_name;

DELETE FROM garden.plant_compatibility
WHERE (species_a_id, species_b_id) IN (
  ('44444444-4444-4111-8111-444444444444', '55555555-5555-4111-8111-555555555555'),
  ('44444444-4444-4111-8111-444444444444', '77777777-7777-4111-8111-777777777777')
);

INSERT INTO garden.plant_compatibility
  (id, species_a_id, species_b_id, relationship_type, reason)
VALUES
  (
    'aaaaaaaa-aaaa-4111-8111-aaaaaaaaaaaa',
    '44444444-4444-4111-8111-444444444444',
    '55555555-5555-4111-8111-555555555555',
    'sinergia',
    'La albahaca ayuda a repeler plagas del tomate.'
  ),
  (
    'bbbbbbbb-bbbb-4111-8111-bbbbbbbbbbbb',
    '44444444-4444-4111-8111-444444444444',
    '77777777-7777-4111-8111-777777777777',
    'incompatible',
    'Compiten por nutrientes y pueden compartir enfermedades fúngicas.'
  )
;

INSERT INTO garden.location_area (id, location_id, name, area_type, exposure)
VALUES
  ('11111111-1111-4111-8111-111111111111', 'e0d4222e-8868-4409-8c50-7f4732a55d8c', 'Patio - Sinergia', 'patio', 'outdoor'),
  ('22222222-2222-4111-8111-222222222222', 'e0d4222e-8868-4409-8c50-7f4732a55d8c', 'Balcón - Conflicto', 'balcony', 'outdoor'),
  ('33333333-3333-4111-8111-333333333333', 'e0d4222e-8868-4409-8c50-7f4732a55d8c', 'Living - Neutral', 'indoor', 'indoor')
ON CONFLICT (id) DO UPDATE
SET name = EXCLUDED.name,
    area_type = EXCLUDED.area_type,
    exposure = EXCLUDED.exposure,
    archived_at = NULL;

DELETE FROM garden.plant
WHERE id IN (
  '66666666-6666-4111-8111-666666666666',
  '99999999-9999-4111-8111-999999999999',
  '00000000-0000-4111-8111-000000000000'
);

INSERT INTO garden.plant
  (id, owner_user_id, species_id, location_id, location_area_id, name, lifecycle_stage)
VALUES
  (
    '66666666-6666-4111-8111-666666666666',
    '073c2d6b-d555-4fb0-89d8-24a6c68265ff',
    '55555555-5555-4111-8111-555555555555',
    'e0d4222e-8868-4409-8c50-7f4732a55d8c',
    '11111111-1111-4111-8111-111111111111',
    'Albahaca compañera',
    'mature'
  ),
  (
    '99999999-9999-4111-8111-999999999999',
    '073c2d6b-d555-4fb0-89d8-24a6c68265ff',
    '77777777-7777-4111-8111-777777777777',
    'e0d4222e-8868-4409-8c50-7f4732a55d8c',
    '22222222-2222-4111-8111-222222222222',
    'Papa conflictiva',
    'mature'
  ),
  (
    '00000000-0000-4111-8111-000000000000',
    '073c2d6b-d555-4fb0-89d8-24a6c68265ff',
    '88888888-8888-4111-8111-888888888888',
    'e0d4222e-8868-4409-8c50-7f4732a55d8c',
    '33333333-3333-4111-8111-333333333333',
    'Lechuga neutral',
    'mature'
  );

COMMIT;
