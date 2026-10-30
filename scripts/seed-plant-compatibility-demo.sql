-- Demo de compatibilidad por ambiente para el usuario de prueba o cualquier usuario registrado.
-- Ejecutar en PostgreSQL con el esquema garden seleccionado.
BEGIN;

-- 0. Asegurar que la tabla de compatibilidad exista
CREATE TABLE IF NOT EXISTS garden.plant_compatibility (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    species_a_id uuid NOT NULL REFERENCES garden.species(id) ON DELETE CASCADE,
    species_b_id uuid NOT NULL REFERENCES garden.species(id) ON DELETE CASCADE,
    relationship_type text NOT NULL,
    reason text,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_plant_compatibility_relationship CHECK (
        relationship_type IN ('sinergia', 'incompatible', 'neutral')
    ),
    CONSTRAINT ux_plant_compatibility_pair UNIQUE (species_a_id, species_b_id)
);

CREATE INDEX IF NOT EXISTS ix_plant_compatibility_species_a ON garden.plant_compatibility(species_a_id);
CREATE INDEX IF NOT EXISTS ix_plant_compatibility_species_b ON garden.plant_compatibility(species_b_id);

DO $$
DECLARE
  v_user_id uuid;
  v_location_id uuid;
BEGIN
  -- 1. IDENTIFICAR O PROVISIONAR USUARIO
  -- Intenta primero con el ID de prueba específico
  SELECT id INTO v_user_id
  FROM accounts.app_user
  WHERE id = 'fc45620e-80ed-486a-87d8-b21a80b5a03b';

  -- Si no existe en esta base, busca el primer usuario registrado
  IF v_user_id IS NULL THEN
    SELECT id INTO v_user_id
    FROM accounts.app_user
    ORDER BY created_at ASC
    LIMIT 1;
  END IF;

  -- Si la base está totalmente vacía de usuarios, crea uno de prueba (password: Password123!)
  IF v_user_id IS NULL THEN
    v_user_id := 'fc45620e-80ed-486a-87d8-b21a80b5a03b';
    INSERT INTO accounts.app_user (
      id, email, password_hash, display_name, plan_tier, time_zone
    ) VALUES (
      v_user_id,
      'demo@botania.com',
      '$2a$11$0.7dC6Qz1hGsqN.7LgUZe.K5nZ5wO4Z5C5f7xR7gY4a9jK1m0q4q.',
      'Usuario BotanIA',
      'freemium',
      'America/Argentina/Buenos_Aires'
    );
  END IF;

  -- 2. IDENTIFICAR O PROVISIONAR UBICACIÓN
  -- Intenta primero con la ubicación específica asociada al usuario
  SELECT id INTO v_location_id
  FROM garden.location
  WHERE id = '122ad2ee-95be-4de8-b4b9-aee59f1e252c'
    AND owner_user_id = v_user_id;

  -- Si no existe, busca la ubicación predeterminada o la primera del usuario
  IF v_location_id IS NULL THEN
    SELECT id INTO v_location_id
    FROM garden.location
    WHERE owner_user_id = v_user_id AND archived_at IS NULL
    ORDER BY is_default DESC, created_at ASC
    LIMIT 1;
  END IF;

  -- Si el usuario no tenía ubicación, le crea una por defecto
  IF v_location_id IS NULL THEN
    v_location_id := '122ad2ee-95be-4de8-b4b9-aee59f1e252c';
    INSERT INTO garden.location (
      id, owner_user_id, name, province_georef_id, province, locality_georef_id, city, country_code, latitude, longitude, is_default
    ) VALUES (
      v_location_id,
      v_user_id,
      'Casa',
      '02',
      'Ciudad Autónoma de Buenos Aires',
      '02000010001',
      'Buenos Aires',
      'AR',
      -34.603700,
      -58.381600,
      true
    );
  END IF;

  RAISE NOTICE 'Sembrando datos para el usuario % en la ubicación %', v_user_id, v_location_id;

  -- 3. INSERTAR / ACTUALIZAR ESPECIES
  INSERT INTO garden.species (id, scientific_name, common_name, category, description)
  VALUES
    ('44444444-4444-4111-8111-444444444444', 'Solanum lycopersicum', 'Tomate', 'vegetable', 'Planta de huerta que requiere sol directo y riego regular.'),
    ('55555555-5555-4111-8111-555555555555', 'Ocimum basilicum', 'Albahaca', 'aromatic', 'Planta aromática sensible al frío y al exceso de agua.'),
    ('77777777-7777-4111-8111-777777777777', 'Solanum tuberosum', 'Papa', 'vegetable', 'Tubérculo de cultivo subterráneo.'),
    ('88888888-8888-4111-8111-888888888888', 'Lactuca sativa', 'Lechuga', 'vegetable', 'Hortaliza de hojas tiernas y crecimiento rápido.')
  ON CONFLICT (id) DO UPDATE
  SET scientific_name = EXCLUDED.scientific_name,
      common_name = EXCLUDED.common_name,
      category = EXCLUDED.category,
      description = EXCLUDED.description;

  -- 4. INSERTAR / ACTUALIZAR COMPATIBILIDADES
  DELETE FROM garden.plant_compatibility
  WHERE id IN (
    'aaaaaaaa-aaaa-4111-8111-aaaaaaaaaaaa',
    'bbbbbbbb-bbbb-4111-8111-bbbbbbbbbbbb'
  )
  OR (species_a_id, species_b_id) IN (
    ('44444444-4444-4111-8111-444444444444', '55555555-5555-4111-8111-555555555555'),
    ('44444444-4444-4111-8111-444444444444', '77777777-7777-4111-8111-777777777777')
  );

  INSERT INTO garden.plant_compatibility (id, species_a_id, species_b_id, relationship_type, reason)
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
  ON CONFLICT (id) DO UPDATE
  SET species_a_id = EXCLUDED.species_a_id,
      species_b_id = EXCLUDED.species_b_id,
      relationship_type = EXCLUDED.relationship_type,
      reason = EXCLUDED.reason;

  -- 5. LIMPIAR DUPLICADOS DE SECTORES SIN DEPENDENCIAS
  DELETE FROM garden.location_area
  WHERE location_id = v_location_id
    AND lower(name) IN ('patio - sinergia', 'balcón - conflicto', 'living - neutral')
    AND id NOT IN (
      '11111111-1111-4111-8111-111111111111',
      '22222222-2222-4111-8111-222222222222',
      '33333333-3333-4111-8111-333333333333'
    )
    AND NOT EXISTS (SELECT 1 FROM garden.plant p WHERE p.location_area_id = garden.location_area.id)
    AND NOT EXISTS (SELECT 1 FROM iot.device d WHERE d.location_area_id = garden.location_area.id);

  -- 6. INSERTAR / ACTUALIZAR SECTORES
  INSERT INTO garden.location_area (id, location_id, name, area_type, exposure)
  VALUES
    ('11111111-1111-4111-8111-111111111111', v_location_id, 'Patio - Sinergia', 'patio', 'outdoor'),
    ('22222222-2222-4111-8111-222222222222', v_location_id, 'Balcón - Conflicto', 'balcony', 'outdoor'),
    ('33333333-3333-4111-8111-333333333333', v_location_id, 'Living - Neutral', 'indoor', 'indoor')
  ON CONFLICT (id) DO UPDATE
  SET location_id = EXCLUDED.location_id,
      name = EXCLUDED.name,
      area_type = EXCLUDED.area_type,
      exposure = EXCLUDED.exposure,
      archived_at = NULL;

  -- 7. INSERTAR / ACTUALIZAR PLANTAS DE PRUEBA
  INSERT INTO garden.plant
    (id, owner_user_id, species_id, location_id, location_area_id, name, lifecycle_stage)
  VALUES
    (
      '66666666-6666-4111-8111-666666666666',
      v_user_id,
      '55555555-5555-4111-8111-555555555555',
      v_location_id,
      '11111111-1111-4111-8111-111111111111',
      'Albahaca compañera',
      'mature'
    ),
    (
      '99999999-9999-4111-8111-999999999999',
      v_user_id,
      '77777777-7777-4111-8111-777777777777',
      v_location_id,
      '22222222-2222-4111-8111-222222222222',
      'Papa conflictiva',
      'mature'
    ),
    (
      '00000000-0000-4111-8111-000000000000',
      v_user_id,
      '88888888-8888-4111-8111-888888888888',
      v_location_id,
      '33333333-3333-4111-8111-333333333333',
      'Lechuga neutral',
      'mature'
    )
  ON CONFLICT (id) DO UPDATE
  SET owner_user_id = EXCLUDED.owner_user_id,
      species_id = EXCLUDED.species_id,
      location_id = EXCLUDED.location_id,
      location_area_id = EXCLUDED.location_area_id,
      name = EXCLUDED.name,
      lifecycle_stage = EXCLUDED.lifecycle_stage,
      archived_at = NULL;
END $$;

COMMIT;
