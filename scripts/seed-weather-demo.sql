-- Datos locales para probar Clima y cuidados antes de implementar autenticación.
-- Ejecutar únicamente en la base de desarrollo de BotanIA.

BEGIN;

INSERT INTO accounts.app_user (
    id,
    email,
    password_hash,
    display_name,
    plan_tier,
    time_zone,
    created_at,
    updated_at
)
VALUES (
    '11111111-1111-1111-1111-111111111111',
    'clima.demo@botania.local',
    'DEVELOPMENT_ONLY_AUTH_NOT_IMPLEMENTED',
    'Usuario Clima Demo',
    'freemium',
    'America/Argentina/Buenos_Aires',
    now(),
    now()
)
ON CONFLICT (id) DO UPDATE SET
    display_name = EXCLUDED.display_name,
    plan_tier = EXCLUDED.plan_tier,
    time_zone = EXCLUDED.time_zone,
    updated_at = now();

INSERT INTO garden.location (
    id,
    owner_user_id,
    name,
    province_georef_id,
    province,
    locality_georef_id,
    city,
    country_code,
    latitude,
    longitude,
    time_zone,
    is_default,
    created_at,
    updated_at
)
VALUES (
    '22222222-2222-2222-2222-222222222222',
    '11111111-1111-1111-1111-111111111111',
    'Casa',
    '02',
    'Ciudad Autónoma de Buenos Aires',
    '0204201001',
    'Caballito',
    'AR',
    -34.616275,
    -58.440551,
    'America/Argentina/Buenos_Aires',
    true,
    now(),
    now()
)
ON CONFLICT (id) DO UPDATE SET
    owner_user_id = EXCLUDED.owner_user_id,
    name = EXCLUDED.name,
    province_georef_id = EXCLUDED.province_georef_id,
    province = EXCLUDED.province,
    locality_georef_id = EXCLUDED.locality_georef_id,
    city = EXCLUDED.city,
    country_code = EXCLUDED.country_code,
    latitude = EXCLUDED.latitude,
    longitude = EXCLUDED.longitude,
    time_zone = EXCLUDED.time_zone,
    is_default = EXCLUDED.is_default,
    updated_at = now();

INSERT INTO garden.species (
    id,
    scientific_name,
    common_name,
    category,
    description,
    created_at,
    updated_at
)
VALUES
    (
        '33333333-3333-3333-3333-333333333331',
        'Ocimum basilicum',
        'Albahaca',
        'aromatic',
        'Planta aromática sensible al frío y al exceso de agua.',
        now(),
        now()
    ),
    (
        '33333333-3333-3333-3333-333333333332',
        'Monstera deliciosa',
        'Monstera',
        'indoor',
        'Planta tropical de interior.',
        now(),
        now()
    ),
    (
        '33333333-3333-3333-3333-333333333333',
        NULL,
        'Suculenta',
        'succulent',
        'Planta de bajo requerimiento hídrico.',
        now(),
        now()
    )
ON CONFLICT (id) DO UPDATE SET
    scientific_name = EXCLUDED.scientific_name,
    common_name = EXCLUDED.common_name,
    category = EXCLUDED.category,
    description = EXCLUDED.description,
    updated_at = now();

INSERT INTO garden.plant (
    id,
    owner_user_id,
    species_id,
    location_id,
    name,
    lifecycle_stage,
    environment,
    pot_type,
    pot_volume_liters,
    notes,
    created_at,
    updated_at
)
VALUES
    (
        '44444444-4444-4444-4444-444444444441',
        '11111111-1111-1111-1111-111111111111',
        '33333333-3333-3333-3333-333333333331',
        '22222222-2222-2222-2222-222222222222',
        'Albahaca',
        'mature',
        'outdoor',
        'plastic',
        5.00,
        'Planta de prueba ubicada en el balcón.',
        now(),
        now()
    ),
    (
        '44444444-4444-4444-4444-444444444442',
        '11111111-1111-1111-1111-111111111111',
        '33333333-3333-3333-3333-333333333332',
        '22222222-2222-2222-2222-222222222222',
        'Monstera',
        'mature',
        'indoor',
        'ceramic',
        12.00,
        'Planta de prueba ubicada en el living.',
        now(),
        now()
    ),
    (
        '44444444-4444-4444-4444-444444444443',
        '11111111-1111-1111-1111-111111111111',
        '33333333-3333-3333-3333-333333333333',
        '22222222-2222-2222-2222-222222222222',
        'Suculenta',
        'mature',
        'covered',
        'terracotta',
        2.00,
        'Planta de prueba ubicada en la galería.',
        now(),
        now()
    )
ON CONFLICT (id) DO UPDATE SET
    owner_user_id = EXCLUDED.owner_user_id,
    species_id = EXCLUDED.species_id,
    location_id = EXCLUDED.location_id,
    name = EXCLUDED.name,
    lifecycle_stage = EXCLUDED.lifecycle_stage,
    environment = EXCLUDED.environment,
    pot_type = EXCLUDED.pot_type,
    pot_volume_liters = EXCLUDED.pot_volume_liters,
    notes = EXCLUDED.notes,
    updated_at = now();

COMMIT;
