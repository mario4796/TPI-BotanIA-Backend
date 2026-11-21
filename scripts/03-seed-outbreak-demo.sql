-- ============================================================================
-- BotanIA - Seed de prueba / demo para Focos de Infección (PostgreSQL / Neon DB)
-- ============================================================================
-- Prerrequisito:
--   Haber ejecutado previamente scripts/02-update-infection-outbreaks.sql
--   (o la migración 20261121043000_InfectionOutbreaks) y seed-argentina-species.sql.
--
-- Qué hace este script:
--   1. Toma automáticamente la localidad (locality_georef_id) del domicilio
--      activo más reciente de un usuario real en la BDD (sin necesidad de
--      editar nada ni poner tu email; opcionalmente podés filtrar por email).
--   2. Crea de forma idempotente 2 usuarios vecinos sintéticos en esa MISMA
--      localidad, cada uno con un Tomate de exterior y 1 diagnóstico reciente
--      de v_condition_code (por defecto 'powdery_mildew' / Oídio) con
--      confidence = 0.88.
--   3. Deja exactamente 2 usuarios distintos con casos recientes en esa localidad:
--      así, cuando subas una foto en tu cuenta real y LM Studio detecte
--      'powdery_mildew' (confianza >= 0.70), se alcanza el umbral de 3 usuarios
--      distintos y se dispara EN VIVO en el centro de notificaciones (campanita),
--      Cuidados diarios, banner en /inicio y /ficha/:id (y Telegram/Push si están activos).
--
-- Seguro e idempotente: se puede correr más de una vez sin duplicar filas.
-- Al final del archivo hay un bloque opcional para limpiar los datos de prueba.
-- ============================================================================

BEGIN;

DO $$
DECLARE
    -- Opcional: dejalo en NULL para detectar automáticamente tu localidad real.
    -- Si tenés varios usuarios en distintas ciudades, podés poner un email específico.
    v_target_user_email text := NULL;
    v_condition_code    text := 'powdery_mildew';

    -- IDs determinísticos para permitir idempotencia y limpieza segura
    v_demo_user_1_id     uuid := '11111111-1111-4111-8111-111111111101';
    v_demo_user_2_id     uuid := '11111111-1111-4111-8111-111111111102';
    v_demo_loc_1_id      uuid := '22222222-2222-4222-8222-222222222201';
    v_demo_loc_2_id      uuid := '22222222-2222-4222-8222-222222222202';
    v_demo_plant_1_id    uuid := '33333333-3333-4333-8333-333333333301';
    v_demo_plant_2_id    uuid := '33333333-3333-4333-8333-333333333302';
    v_demo_assess_1_id   uuid := '44444444-4444-4444-8444-444444444401';
    v_demo_assess_2_id   uuid := '44444444-4444-4444-8444-444444444402';

    v_target_loc         record;
    v_species_id         uuid;
BEGIN
    -- 1. Verificar que exista el código de afección en el catálogo normalizado
    IF NOT EXISTS (
        SELECT 1 FROM guidance.plant_condition
        WHERE code = v_condition_code AND is_outbreak_eligible = true
    ) THEN
        RAISE EXCEPTION 'El código de afección "%" no existe o no es elegible para focos. Ejecutá primero 02-update-infection-outbreaks.sql.', v_condition_code;
    END IF;

    -- 2. Obtener el domicilio activo de un usuario real (por email si se indicó, o el más reciente)
    SELECT l.province_georef_id, l.province, l.locality_georef_id, l.city,
           l.country_code, l.latitude, l.longitude, l.time_zone, u.display_name
    INTO v_target_loc
    FROM garden.location l
    JOIN accounts.app_user u ON u.id = l.owner_user_id
    WHERE l.archived_at IS NULL
      AND u.disabled_at IS NULL
      AND u.id NOT IN (v_demo_user_1_id, v_demo_user_2_id)
      AND (
          v_target_user_email IS NULL
          OR btrim(v_target_user_email) = ''
          OR lower(u.email) = lower(btrim(v_target_user_email))
      )
    ORDER BY l.is_default DESC, l.updated_at DESC, l.created_at DESC
    LIMIT 1;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'No se encontró ningún domicilio activo de un usuario real en garden.location. Creá al menos una cuenta con domicilio antes de correr la seed.';
    END IF;

    -- 3. Buscar la especie Tomate (o crearla si el seed de especies no se corrió)
    SELECT id INTO v_species_id
    FROM garden.species
    WHERE lower(scientific_name) = 'solanum lycopersicum'
    LIMIT 1;

    IF v_species_id IS NULL THEN
        INSERT INTO garden.species (scientific_name, common_name, category, description, base_watering_interval_hours, watering_demand, watering_criterion)
        VALUES ('Solanum lycopersicum', 'Tomate', 'vegetable', 'Hortaliza de huerta de estación cálida.', 48, 'medium', 'Comprobar la humedad del sustrato antes de regar.')
        RETURNING id INTO v_species_id;
    END IF;

    -- 4. Crear o actualizar los 2 usuarios vecinos sintéticos (sin acceso de login real)
    INSERT INTO accounts.app_user (id, email, password_hash, display_name, time_zone)
    VALUES
        (v_demo_user_1_id, 'demo.foco.vecino1@botania.local', 'DEMO_SYNTHETIC_NO_LOGIN', 'Vecino Demo 1', v_target_loc.time_zone),
        (v_demo_user_2_id, 'demo.foco.vecino2@botania.local', 'DEMO_SYNTHETIC_NO_LOGIN', 'Vecino Demo 2', v_target_loc.time_zone)
    ON CONFLICT (id) DO UPDATE SET
        disabled_at = NULL,
        updated_at = now();

    -- 5. Crear o actualizar sus 2 domicilios en la MISMA localidad que tu cuenta
    INSERT INTO garden.location (
        id, owner_user_id, name, province_georef_id, province,
        locality_georef_id, city, country_code, latitude, longitude, time_zone, is_default
    )
    VALUES
        (v_demo_loc_1_id, v_demo_user_1_id, 'Huerta Vecino 1',
         v_target_loc.province_georef_id, v_target_loc.province,
         v_target_loc.locality_georef_id, v_target_loc.city,
         v_target_loc.country_code, v_target_loc.latitude, v_target_loc.longitude, v_target_loc.time_zone, true),
        (v_demo_loc_2_id, v_demo_user_2_id, 'Balcón Vecino 2',
         v_target_loc.province_georef_id, v_target_loc.province,
         v_target_loc.locality_georef_id, v_target_loc.city,
         v_target_loc.country_code, v_target_loc.latitude, v_target_loc.longitude, v_target_loc.time_zone, true)
    ON CONFLICT (id) DO UPDATE SET
        province_georef_id = EXCLUDED.province_georef_id,
        province = EXCLUDED.province,
        locality_georef_id = EXCLUDED.locality_georef_id,
        city = EXCLUDED.city,
        latitude = EXCLUDED.latitude,
        longitude = EXCLUDED.longitude,
        archived_at = NULL,
        updated_at = now();

    -- 6. Crear o actualizar las 2 plantas de prueba (Tomate en exterior)
    INSERT INTO garden.plant (
        id, owner_user_id, species_id, location_id, name, lifecycle_stage, environment, pot_type
    )
    VALUES
        (v_demo_plant_1_id, v_demo_user_1_id, v_species_id, v_demo_loc_1_id, 'Tomate vecino 1', 'mature', 'outdoor', 'Maceta'),
        (v_demo_plant_2_id, v_demo_user_2_id, v_species_id, v_demo_loc_2_id, 'Tomate vecino 2', 'mature', 'outdoor', 'Maceta')
    ON CONFLICT (id) DO UPDATE SET
        location_id = EXCLUDED.location_id,
        species_id = EXCLUDED.species_id,
        archived_at = NULL,
        updated_at = now();

    -- 7. Limpiar cualquier foco demo anterior de esa localidad+afección para arrancar en 2/3
    DELETE FROM inbox.notifications
    WHERE source_type = 'outbreak'
      AND source_id IN (
          SELECT id FROM guidance.infection_outbreak
          WHERE locality_georef_id = v_target_loc.locality_georef_id
            AND condition_code = v_condition_code
      );

    DELETE FROM guidance.infection_outbreak
    WHERE locality_georef_id = v_target_loc.locality_georef_id
      AND condition_code = v_condition_code;

    -- 8. Insertar los 2 diagnósticos recientes (hace 2 días y hace 1 día)
    INSERT INTO guidance.health_assessment (
        id, plant_id, health_status, summary, source, condition_label, condition_code, trigger_code, confidence, assessed_at
    )
    VALUES
        (v_demo_assess_1_id, v_demo_plant_1_id, 'worsening',
         'Caso demo anónimo: se observa polvillo blanco compatible con oídio en hojas superiores.',
         'ai', 'Empeorando', v_condition_code, 'photo_diagnosis', 0.8800, now() - interval '2 days'),
        (v_demo_assess_2_id, v_demo_plant_2_id, 'worsening',
         'Caso demo anónimo: avance de manchas blanquecinas polvorientas en follaje.',
         'ai', 'Empeorando', v_condition_code, 'photo_diagnosis', 0.8600, now() - interval '1 day')
    ON CONFLICT (id) DO UPDATE SET
        condition_code = EXCLUDED.condition_code,
        confidence = EXCLUDED.confidence,
        assessed_at = EXCLUDED.assessed_at;

    RAISE NOTICE 'Seed lista (tomada del domicilio de "%") en localidad "%" (georef=%). Hay 2 usuarios distintos con "%". El próximo diagnóstico válido en esa localidad disparará el foco.',
        v_target_loc.display_name, v_target_loc.city, v_target_loc.locality_georef_id, v_condition_code;
END $$;

COMMIT;

-- ============================================================================
-- BLOQUE DE LIMPIEZA (ejecutar aparte cuando termines de probar)
-- ============================================================================
/*
BEGIN;

DELETE FROM inbox.notifications
WHERE source_type = 'outbreak'
  AND source_id IN (
      SELECT id FROM guidance.infection_outbreak
      WHERE locality_georef_id IN (
          SELECT locality_georef_id FROM garden.location
          WHERE id IN ('22222222-2222-4222-8222-222222222201', '22222222-2222-4222-8222-222222222202')
      )
  );

DELETE FROM guidance.infection_outbreak
WHERE locality_georef_id IN (
    SELECT locality_georef_id FROM garden.location
    WHERE id IN ('22222222-2222-4222-8222-222222222201', '22222222-2222-4222-8222-222222222202')
);

DELETE FROM guidance.health_assessment
WHERE id IN ('44444444-4444-4444-8444-444444444401', '44444444-4444-4444-8444-444444444402');

DELETE FROM garden.plant
WHERE id IN ('33333333-3333-4333-8333-333333333301', '33333333-3333-4333-8333-333333333302');

DELETE FROM garden.location
WHERE id IN ('22222222-2222-4222-8222-222222222201', '22222222-2222-4222-8222-222222222202');

DELETE FROM accounts.app_user
WHERE id IN ('11111111-1111-4111-8111-111111111101', '11111111-1111-4111-8111-111111111102');

COMMIT;
*/
