-- BotanIA MVP2 - Creación del esquema PostgreSQL unificado y completo
-- Ejecutar sobre una base vacía.

BEGIN;

CREATE SCHEMA IF NOT EXISTS accounts;
CREATE SCHEMA IF NOT EXISTS garden;
CREATE SCHEMA IF NOT EXISTS iot;
CREATE SCHEMA IF NOT EXISTS guidance;
CREATE SCHEMA IF NOT EXISTS inbox;
CREATE SCHEMA IF NOT EXISTS store;

-- ============================================================================
-- 1. ACCOUNTS (Usuarios y autenticación)
-- ============================================================================
CREATE TABLE accounts.app_user (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    email text NOT NULL,
    password_hash text NOT NULL,
    display_name text NOT NULL,
    phone text,
    birth_date date,
    avatar_url text,
    temperature_unit text NOT NULL DEFAULT 'celsius',
    plan_tier text NOT NULL DEFAULT 'freemium',
    role text NOT NULL DEFAULT 'user',
    time_zone text NOT NULL DEFAULT 'America/Argentina/Buenos_Aires',
    telegram_chat_id bigint,
    telegram_username text,
    telegram_link_code text,
    telegram_link_expires_at timestamptz,
    telegram_linked_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    disabled_at timestamptz,
    CONSTRAINT ck_app_user_email_not_blank CHECK (btrim(email) <> ''),
    CONSTRAINT ck_app_user_password_hash_not_blank CHECK (btrim(password_hash) <> ''),
    CONSTRAINT ck_app_user_display_name_not_blank CHECK (btrim(display_name) <> ''),
    CONSTRAINT ck_app_user_plan_tier CHECK (plan_tier IN ('freemium', 'premium')),
    CONSTRAINT ck_app_user_temperature_unit CHECK (temperature_unit IN ('celsius', 'fahrenheit'))
);

CREATE UNIQUE INDEX ux_app_user_email_normalized
    ON accounts.app_user (lower(email));

CREATE UNIQUE INDEX ux_app_user_telegram_chat_id 
    ON accounts.app_user (telegram_chat_id) 
    WHERE telegram_chat_id IS NOT NULL;

CREATE INDEX ix_app_user_telegram_link_code 
    ON accounts.app_user (telegram_link_code) 
    WHERE telegram_link_code IS NOT NULL;

CREATE TABLE accounts.password_reset_token (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE CASCADE,
    token_hash text NOT NULL,
    expires_at timestamptz NOT NULL,
    used_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_password_reset_token_hash_not_blank CHECK (btrim(token_hash) <> ''),
    CONSTRAINT ck_password_reset_token_expiry CHECK (expires_at > created_at)
);

CREATE UNIQUE INDEX ux_password_reset_token_hash
    ON accounts.password_reset_token (token_hash);

CREATE INDEX ix_password_reset_token_user_created
    ON accounts.password_reset_token (user_id, created_at DESC);

-- ============================================================================
-- 2. GARDEN (Ubicaciones, especies, plantas, fotos, cuidados y tareas)
-- ============================================================================
CREATE TABLE garden.location (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    owner_user_id uuid NOT NULL REFERENCES accounts.app_user(id),
    name text NOT NULL,
    province_georef_id text NOT NULL,
    province text NOT NULL,
    locality_georef_id text NOT NULL,
    city text NOT NULL,
    country_code char(2) NOT NULL DEFAULT 'AR',
    latitude numeric(9,6) NOT NULL,
    longitude numeric(9,6) NOT NULL,
    time_zone text NOT NULL DEFAULT 'America/Argentina/Buenos_Aires',
    is_default boolean NOT NULL DEFAULT false,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    archived_at timestamptz,
    CONSTRAINT ck_location_name_not_blank CHECK (btrim(name) <> ''),
    CONSTRAINT ck_location_province_georef_id_not_blank CHECK (btrim(province_georef_id) <> ''),
    CONSTRAINT ck_location_province_not_blank CHECK (btrim(province) <> ''),
    CONSTRAINT ck_location_locality_georef_id_not_blank CHECK (btrim(locality_georef_id) <> ''),
    CONSTRAINT ck_location_city_not_blank CHECK (btrim(city) <> ''),
    CONSTRAINT ck_location_country_code_ar CHECK (country_code = 'AR'),
    CONSTRAINT ck_location_latitude CHECK (latitude BETWEEN -90 AND 90),
    CONSTRAINT ck_location_longitude CHECK (longitude BETWEEN -180 AND 180),
    CONSTRAINT ux_location_id_owner UNIQUE (id, owner_user_id)
);

CREATE INDEX ix_location_owner ON garden.location(owner_user_id);

CREATE UNIQUE INDEX ux_location_active_name_per_owner
    ON garden.location(owner_user_id, lower(name))
    WHERE archived_at IS NULL;

CREATE UNIQUE INDEX ux_location_default_per_owner
    ON garden.location(owner_user_id)
    WHERE is_default = true AND archived_at IS NULL;

CREATE INDEX ix_location_georef
    ON garden.location(province_georef_id, locality_georef_id);

CREATE TABLE garden.location_area (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    location_id uuid NOT NULL REFERENCES garden.location(id) ON DELETE RESTRICT,
    name text NOT NULL,
    area_type text,
    exposure text,
    notes text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    archived_at timestamptz,
    CONSTRAINT ck_location_area_name_not_blank CHECK (btrim(name) <> ''),
    CONSTRAINT ck_location_area_type CHECK (
        area_type IS NULL OR area_type IN (
            'indoor', 'patio', 'balcony', 'terrace',
            'garden', 'greenhouse', 'other'
        )
    ),
    CONSTRAINT ck_location_area_exposure CHECK (
        exposure IS NULL OR exposure IN ('indoor', 'outdoor', 'covered')
    ),
    CONSTRAINT ux_location_area_id_location UNIQUE (id, location_id)
);

CREATE INDEX ix_location_area_location
    ON garden.location_area(location_id);

CREATE UNIQUE INDEX ux_location_area_active_name
    ON garden.location_area(location_id, lower(name))
    WHERE archived_at IS NULL;

CREATE TABLE garden.travel_mode (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE CASCADE,
    location_id uuid NOT NULL REFERENCES garden.location(id) ON DELETE CASCADE,
    token varchar(256) NOT NULL,
    started_at timestamptz NOT NULL DEFAULT now(),
    ends_at timestamptz NOT NULL,
    revoked_at timestamptz,
    CONSTRAINT uq_travel_mode_token UNIQUE (token)
);

CREATE INDEX ix_travel_mode_location_id ON garden.travel_mode(location_id);
CREATE INDEX ix_travel_mode_user_id ON garden.travel_mode(user_id);
CREATE INDEX ix_travel_mode_active_by_location ON garden.travel_mode(location_id, revoked_at, ends_at);

CREATE TABLE garden.species (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    scientific_name text,
    common_name text NOT NULL,
    category text,
    description text,
    base_watering_interval_hours integer,
    watering_demand text,
    watering_criterion text,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_species_common_name_not_blank CHECK (btrim(common_name) <> ''),
    CONSTRAINT ck_species_base_watering_interval CHECK (
        base_watering_interval_hours IS NULL OR base_watering_interval_hours > 0
    ),
    CONSTRAINT ck_species_watering_demand CHECK (
        watering_demand IS NULL OR watering_demand IN ('low', 'medium', 'high', 'unknown')
    )
);

CREATE UNIQUE INDEX ux_species_scientific_name
    ON garden.species(lower(scientific_name))
    WHERE scientific_name IS NOT NULL;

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

CREATE TABLE garden.plant (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    owner_user_id uuid NOT NULL REFERENCES accounts.app_user(id),
    species_id uuid REFERENCES garden.species(id),
    location_id uuid NOT NULL,
    location_area_id uuid,
    name text NOT NULL,
    lifecycle_stage text NOT NULL DEFAULT 'mature',
    environment text,
    pot_type text,
    pot_volume_liters numeric(8,2),
    calculated_watering_interval_hours integer,
    watering_source text NOT NULL DEFAULT 'catalog',
    acquired_at date,
    notes text,
    seedling_started_at timestamptz,
    cotyledons_unfolded_at timestamptz,
    true_leaves_appeared_at timestamptz,
    stem_hardened_at timestamptz,
    transplanted_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    archived_at timestamptz,
    CONSTRAINT ck_plant_name_not_blank CHECK (btrim(name) <> ''),
    CONSTRAINT ck_plant_lifecycle_stage CHECK (
        lifecycle_stage IN ('seed', 'seedling', 'juvenile', 'mature')
    ),
    CONSTRAINT ck_plant_environment CHECK (
        environment IS NULL OR environment IN ('indoor', 'outdoor', 'covered')
    ),
    CONSTRAINT ck_plant_pot_volume CHECK (
        pot_volume_liters IS NULL OR pot_volume_liters > 0
    ),
    CONSTRAINT ck_plant_watering_interval CHECK (
        calculated_watering_interval_hours IS NULL OR calculated_watering_interval_hours > 0
    ),
    CONSTRAINT ck_plant_watering_source CHECK (
        watering_source IN ('catalog', 'fallback', 'sensor', 'user')
    ),
    CONSTRAINT fk_plant_owned_location
        FOREIGN KEY (location_id, owner_user_id)
        REFERENCES garden.location(id, owner_user_id)
        ON DELETE RESTRICT,
    CONSTRAINT fk_plant_location_area
        FOREIGN KEY (location_area_id, location_id)
        REFERENCES garden.location_area(id, location_id)
        ON DELETE RESTRICT
);

CREATE INDEX ix_plant_owner ON garden.plant(owner_user_id);
CREATE INDEX ix_plant_location ON garden.plant(location_id);
CREATE INDEX ix_plant_location_area ON garden.plant(location_area_id);
CREATE INDEX ix_plant_species ON garden.plant(species_id);

CREATE TABLE garden.plant_photo (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id) ON DELETE CASCADE,
    storage_key text NOT NULL,
    kind text NOT NULL DEFAULT 'progress',
    alt_text text,
    captured_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    archived_at timestamptz,
    health_status text,
    health_summary text,
    CONSTRAINT ck_plant_photo_storage_key_not_blank CHECK (btrim(storage_key) <> ''),
    CONSTRAINT ck_plant_photo_kind CHECK (
        kind IN ('profile', 'identification', 'diagnosis', 'progress')
    )
);

CREATE INDEX ix_plant_photo_plant_captured
    ON garden.plant_photo(plant_id, captured_at DESC);

CREATE TABLE garden.nursery (
                                id uuid PRIMARY KEY,
                                name text NOT NULL,
                                address_line text NOT NULL,
                                latitude numeric(9,6) NOT NULL,
                                longitude numeric(9,6) NOT NULL,
                                hours_label text NOT NULL,
                                categories text NOT NULL,
                                created_at timestamptz NOT NULL DEFAULT now(),
                                archived_at timestamptz,
                                CONSTRAINT ck_nursery_name_not_blank CHECK (btrim(name) <> ''),
                                CONSTRAINT ck_nursery_address_not_blank CHECK (btrim(address_line) <> ''),
                                CONSTRAINT ck_nursery_hours_not_blank CHECK (btrim(hours_label) <> ''),
                                CONSTRAINT ck_nursery_categories_not_blank CHECK (btrim(categories) <> ''),
                                CONSTRAINT ck_nursery_latitude CHECK (latitude BETWEEN -90 AND 90),
                                CONSTRAINT ck_nursery_longitude CHECK (longitude BETWEEN -180 AND 180)
);

CREATE TABLE garden.nursery_review (
                                       id uuid PRIMARY KEY,
                                       nursery_id uuid NOT NULL REFERENCES garden.nursery(id) ON DELETE CASCADE,
                                       author_name text NOT NULL,
                                       rating integer NOT NULL,
                                       comment text NOT NULL,
                                       created_at timestamptz NOT NULL DEFAULT now(),
                                       CONSTRAINT ck_nursery_review_author_not_blank CHECK (btrim(author_name) <> ''),
                                       CONSTRAINT ck_nursery_review_comment_not_blank CHECK (btrim(comment) <> ''),
                                       CONSTRAINT ck_nursery_review_rating CHECK (rating BETWEEN 1 AND 5)
);

CREATE INDEX ix_nursery_review_nursery ON garden.nursery_review(nursery_id);

INSERT INTO garden.nursery (id, name, address_line, latitude, longitude, hours_label, categories, created_at) VALUES
                                                                                                                  ('a1111111-1111-4111-8111-111111111111', 'Vivero orgánico EcoSemilla', 'Av. Santa Fe 3421, Palermo, CABA', -34.588700, -58.415800, 'Abierto · cierra 19:30', 'Plantas de interior,Sustratos y abonos', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a2222222-2222-4222-8222-222222222222', 'Vivero La Raíz', 'Honduras 4780, Palermo, CABA', -34.581000, -58.436000, 'Abierto · cierra 18:30', 'Plantas de interior,Macetas', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a3333333-3333-4333-8333-333333333333', 'Jardín botánico de suministros', 'Gorriti 5120, Palermo, CABA', -34.606500, -58.424500, 'Abierto · cierra 20:00', 'Plantines de huerta,Semillas y tierra', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a4444444-4444-4444-8444-444444444444', 'Vivero Norte', 'Av. Cabildo 2200, Belgrano, CABA', -34.562800, -58.458000, 'Abierto · cierra 19:00', 'Árboles,Plantas de exterior', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a5555555-5555-4555-8555-555555555555', 'Vivero Nueva Córdoba', 'Obispo Trejo 1200, Córdoba', -31.424000, -64.186000, 'Abierto · cierra 19:00', 'Plantas de interior,Sustratos y abonos', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a6666666-6666-4666-8666-666666666666', 'Vivero General Paz', 'Av. Poeta Lugones 250, Córdoba', -31.410000, -64.175000, 'Abierto · cierra 18:00', 'Plantines de huerta', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a7777777-7777-4777-8777-777777777777', 'Vivero Pichincha', 'San Martín 1400, Rosario', -32.948500, -60.644000, 'Abierto · cierra 19:30', 'Plantas de interior,Macetas', '2026-09-01 12:00:00+00'),
                                                                                                                  ('a8888888-8888-4888-8888-888888888888', 'Vivero Fisherton', 'Bv. Wilde 1800, Rosario', -32.930000, -60.670000, 'Abierto · cierra 18:30', 'Árboles,Semillas y tierra', '2026-09-01 12:00:00+00');

INSERT INTO garden.nursery_review (id, nursery_id, author_name, rating, comment, created_at) VALUES
                                                                                                 ('b1111111-1111-4111-8111-111111111111', 'a1111111-1111-4111-8111-111111111111', 'Mariana R.', 5, 'Buena variedad de plantas de interior y sustratos. Me ayudaron a elegir una planta para un ambiente con poca luz.', '2026-10-02 18:30:00+00'),
                                                                                                 ('b2222222-2222-4222-8222-222222222222', 'a1111111-1111-4111-8111-111111111111', 'Lucas P.', 4, 'Buen asesoramiento y precios claros. El sábado estaba lleno, pero atendieron rápido.', '2026-09-12 15:00:00+00'),
                                                                                                 ('b3333333-3333-4333-8333-333333333333', 'a2222222-2222-4222-8222-222222222222', 'Sofía M.', 5, 'Maceta y planta salieron sanas. Volvería a comprar el sustrato.', '2026-10-02 18:30:00+00'),
                                                                                                 ('b4444444-4444-4444-8444-444444444444', 'a3333333-3333-4333-8333-333333333333', 'Ana G.', 5, 'Conseguí plantines de huerta y tierra en el mismo lugar.', '2026-09-12 15:00:00+00'),
                                                                                                 ('b5555555-5555-4555-8555-555555555555', 'a3333333-3333-4333-8333-333333333333', 'Diego F.', 4, 'Buena semilla de estación. El local cierra puntual.', '2026-10-02 18:30:00+00'),
                                                                                                 ('b6666666-6666-4666-8666-666666666666', 'a5555555-5555-4555-8555-555555555555', 'Valentina S.', 5, 'Tienen plantas chicas para balcón y explican el riego.', '2026-10-02 18:30:00+00'),
                                                                                                 ('b7777777-7777-4777-8777-777777777777', 'a7777777-7777-4777-8777-777777777777', 'Martín L.', 4, 'Buena atención y macetas de varios tamaños.', '2026-09-12 15:00:00+00');

-- ============================================================================
-- SEMILLAS Y CATÁLOGO BASE DE ESPECIES Y COMPATIBILIDAD
-- ============================================================================
INSERT INTO garden.species (id, scientific_name, common_name, category, description)
VALUES
  ('44444444-4444-4111-8111-444444444444', 'Solanum lycopersicum', 'Tomate', 'vegetable', 'Planta de huerta que requiere sol directo y riego regular.'),
  ('55555555-5555-4111-8111-555555555555', 'Ocimum basilicum', 'Albahaca', 'aromatic', 'Planta aromática sensible al frío y al exceso de agua.'),
  ('77777777-7777-4111-8111-777777777777', 'Solanum tuberosum', 'Papa', 'vegetable', 'Tubérculo de cultivo subterráneo.'),
  ('88888888-8888-4111-8111-888888888888', 'Lactuca sativa', 'Lechuga', 'vegetable', 'Hortaliza de hojas tiernas y crecimiento rápido.'),
  ('33333333-3333-3333-3333-333333333332', 'Monstera deliciosa', 'Monstera', 'indoor', 'Planta tropical de interior.'),
  ('33333333-3333-3333-3333-333333333333', NULL, 'Suculenta', 'succulent', 'Planta de bajo requerimiento hídrico.')
ON CONFLICT (id) DO UPDATE
SET scientific_name = EXCLUDED.scientific_name,
    common_name = EXCLUDED.common_name,
    category = EXCLUDED.category,
    description = EXCLUDED.description;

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

-- ============================================================================
-- 3. INTERESTS (Lista de intereses)
-- ============================================================================
CREATE TABLE garden.interest_item (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    owner_user_id uuid NOT NULL
        REFERENCES accounts.app_user(id)
        ON DELETE CASCADE,
    common_name text NOT NULL,
    scientific_name text,
    category text,
    confidence text NOT NULL DEFAULT 'baja',
    habit text,
    visual_diagnosis text,
    water_demand text NOT NULL DEFAULT 'desconocida',
    recommended_light text,
    recommended_substrate text,
    watering_criteria text,
    warnings text[] NOT NULL DEFAULT '{}',
    photo_storage_key text,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_interest_item_common_name_not_blank
        CHECK (btrim(common_name) <> ''),
    CONSTRAINT ck_interest_item_confidence
        CHECK (confidence IN ('alta', 'media', 'baja')),
    CONSTRAINT ck_interest_item_water_demand
        CHECK (water_demand IN ('baja', 'media', 'alta', 'desconocida'))
);

CREATE INDEX ix_interest_item_owner_created
    ON garden.interest_item(owner_user_id, created_at DESC);

CREATE UNIQUE INDEX ux_interest_item_owner_plant
    ON garden.interest_item(
        owner_user_id,
        lower(common_name),
        lower(coalesce(scientific_name, ''))
    );

-- ============================================================================
-- 4. STORE (Productos, pedidos y pagos)
-- ============================================================================
CREATE TABLE store.products (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    title varchar(255) NOT NULL,
    description text,
    stock integer NOT NULL DEFAULT 0 CHECK (stock >= 0),
    price decimal(10, 2) NOT NULL CHECK (price >= 0),
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE store.product_images (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    product_id uuid NOT NULL
        REFERENCES store.products(id)
        ON DELETE CASCADE,
    image_url varchar(500) NOT NULL,
    is_main boolean NOT NULL DEFAULT false,
    created_at timestamptz NOT NULL DEFAULT now()
);

CREATE UNIQUE INDEX ux_product_images_main
    ON store.product_images(product_id)
    WHERE is_main = true;

CREATE TABLE store.orders (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL
        REFERENCES accounts.app_user(id)
        ON DELETE RESTRICT,
    total_amount decimal(10, 2) NOT NULL CHECK (total_amount >= 0),
    shipping_address text NOT NULL DEFAULT '',
    shipping_postal_code varchar(20) NOT NULL DEFAULT '',
    shipping_distance_km decimal(10, 2),
    shipping_amount decimal(10, 2) NOT NULL DEFAULT 0 CHECK (shipping_amount >= 0),
    status varchar(50) NOT NULL DEFAULT 'pending',
    mp_payment_id varchar(100),
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_order_status
        CHECK (status IN ('pending', 'approved', 'rejected', 'shipped'))
);

CREATE INDEX ix_orders_user_created
    ON store.orders(user_id, created_at DESC);

CREATE INDEX ix_orders_status
    ON store.orders(status);

CREATE TABLE store.order_items (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    order_id uuid NOT NULL
        REFERENCES store.orders(id)
        ON DELETE CASCADE,
    product_id uuid NOT NULL
        REFERENCES store.products(id)
        ON DELETE RESTRICT,
    quantity integer NOT NULL CHECK (quantity > 0),
    unit_price decimal(10, 2) NOT NULL CHECK (unit_price >= 0)
);

CREATE INDEX ix_order_items_order
    ON store.order_items(order_id);

CREATE INDEX ix_order_items_product
    ON store.order_items(product_id);

INSERT INTO store.products (id, title, description, stock, price)
VALUES
  (
    '11111111-1111-4111-8111-111111111101',
    'Sensor de humedad capacitivo v1.2',
    'Medidor analógico anticorrosivo de humedad en sustrato para proyectos IoT. Compatible con ESP32 y Arduino (3,3 V–5 V DC). Tecnología capacitiva resistente a la corrosión.',
    25,
    3500.00
  ),
  (
    '11111111-1111-4111-8111-111111111102',
    'Válvula solenoide de 12 V para riego',
    'Electroválvula normalmente cerrada para control automático de paso de agua. Rosca de 1/2 pulgada y alimentación de 12 V DC. Para jardinería, acuarios y sistemas de riego.',
    15,
    8900.00
  ),
  (
    '11111111-1111-4111-8111-111111111103',
    'Panel solar monocristalino de 5 W',
    'Módulo solar compacto para alimentación autónoma de sensores IoT. Conexión USB tipo C (5,4 V / 6,8 V). Protección IP65 para uso exterior.',
    10,
    70000.00
  ),
  (
    '11111111-1111-4111-8111-111111111104',
    'Lámpara LED de cultivo full spectrum de 50 W',
    'Chip LED de espectro completo para fotosíntesis con conexión directa a 220 V. Alimentación directa de 220 V AC con driver integrado. Espectro completo para crecimiento y floración.',
    20,
    10000.00
  ),
  (
    '11111111-1111-4111-8111-111111111105',
    'Kit de maceta con autoriego inteligente IoT',
    'Maceta con depósito de agua, bomba sumergible, sensor e integración ESP32. Incluye maceta, bomba de 5 V, sensor y ESP32. Reserva de agua de 1,5 litros.',
    12,
    60000.00
  )
ON CONFLICT (id) DO UPDATE
SET title = EXCLUDED.title,
    description = EXCLUDED.description,
    price = EXCLUDED.price;

INSERT INTO store.product_images (id, product_id, image_url, is_main)
VALUES
  ('11111111-1111-4111-8111-111111111201', '11111111-1111-4111-8111-111111111101', '/products/sensor-humedad.jpg', true),
  ('11111111-1111-4111-8111-111111111202', '11111111-1111-4111-8111-111111111102', '/products/valvula-solenoide.jpg', true),
  ('11111111-1111-4111-8111-111111111203', '11111111-1111-4111-8111-111111111103', '/products/panel-solar.jpg', true),
  ('11111111-1111-4111-8111-111111111204', '11111111-1111-4111-8111-111111111104', '/products/lampara-led.jpg', true),
  ('11111111-1111-4111-8111-111111111205', '11111111-1111-4111-8111-111111111105', '/products/kit-botania.jpg', true)
ON CONFLICT (id) DO UPDATE
SET product_id = EXCLUDED.product_id,
    image_url = EXCLUDED.image_url,
    is_main = EXCLUDED.is_main;

-- ============================================================================
-- 5. IOT (Dispositivos, sensores, lecturas y comandos)
-- ============================================================================
CREATE TABLE iot.device (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    owner_user_id uuid NOT NULL REFERENCES accounts.app_user(id),
    location_id uuid NOT NULL,
    location_area_id uuid,
    external_id text NOT NULL,
    name text NOT NULL,
    model text,
    firmware_version text,
    status text NOT NULL DEFAULT 'provisioning',
    last_seen_at timestamptz,
    current_boot_id uuid,
    last_telemetry_observed_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    retired_at timestamptz,
    CONSTRAINT ck_device_external_id_not_blank CHECK (btrim(external_id) <> ''),
    CONSTRAINT ck_device_name_not_blank CHECK (btrim(name) <> ''),
    CONSTRAINT ck_device_status CHECK (
        status IN ('provisioning', 'online', 'offline', 'fault', 'retired')
    ),
    CONSTRAINT fk_device_owned_location
        FOREIGN KEY (location_id, owner_user_id)
        REFERENCES garden.location(id, owner_user_id)
        ON DELETE RESTRICT,
    CONSTRAINT fk_device_location_area
        FOREIGN KEY (location_area_id, location_id)
        REFERENCES garden.location_area(id, location_id)
        ON DELETE RESTRICT
);

CREATE UNIQUE INDEX ux_device_external_id ON iot.device(external_id);
CREATE INDEX ix_device_owner ON iot.device(owner_user_id);
CREATE INDEX ix_device_location ON iot.device(location_id);
CREATE INDEX ix_device_location_area ON iot.device(location_area_id);
CREATE INDEX ix_device_online_last_seen ON iot.device(last_seen_at)
    WHERE retired_at IS NULL AND status = 'online';

CREATE TABLE iot.device_pairing (
    id uuid CONSTRAINT pk_device_pairing PRIMARY KEY,
    external_id text NOT NULL,
    code_hash text NOT NULL,
    created_at timestamptz NOT NULL,
    expires_at timestamptz,
    revoked_at timestamptz,
    consumed_at timestamptz,
    CONSTRAINT ck_pairing_dates CHECK (
        (expires_at IS NULL OR expires_at > created_at)
        AND (consumed_at IS NULL OR consumed_at >= created_at)
        AND (revoked_at IS NULL OR revoked_at >= created_at)
    ),
    CONSTRAINT ck_pairing_hash CHECK (code_hash ~ '^[0-9a-f]{64}$'),
    CONSTRAINT ck_pairing_external_id CHECK (external_id ~ '^[A-Za-z0-9_-]{1,64}$')
);

CREATE UNIQUE INDEX ux_pairing_hash ON iot.device_pairing(code_hash);
CREATE INDEX ix_pairing_expiration ON iot.device_pairing(expires_at);
CREATE UNIQUE INDEX ux_device_activation_pending ON iot.device_pairing(external_id)
    WHERE consumed_at IS NULL AND revoked_at IS NULL;

CREATE TABLE iot.device_plant_assignment (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    device_id uuid NOT NULL REFERENCES iot.device(id),
    plant_id uuid NOT NULL REFERENCES garden.plant(id),
    assigned_at timestamptz NOT NULL DEFAULT now(),
    unassigned_at timestamptz,
    CONSTRAINT ck_assignment_dates CHECK (
        unassigned_at IS NULL OR unassigned_at >= assigned_at
    )
);

CREATE UNIQUE INDEX ux_device_active_assignment
    ON iot.device_plant_assignment(device_id)
    WHERE unassigned_at IS NULL;

CREATE INDEX ix_assignment_plant_history
    ON iot.device_plant_assignment(plant_id, assigned_at DESC);

CREATE TABLE iot.device_sensor (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    device_id uuid NOT NULL REFERENCES iot.device(id) ON DELETE CASCADE,
    sensor_key text NOT NULL,
    measurement_type text NOT NULL,
    unit text NOT NULL,
    calibration_version text,
    enabled boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_device_sensor_key_not_blank CHECK (btrim(sensor_key) <> ''),
    CONSTRAINT ck_device_sensor_measurement_not_blank CHECK (btrim(measurement_type) <> ''),
    CONSTRAINT ck_device_sensor_unit_not_blank CHECK (btrim(unit) <> ''),
    CONSTRAINT ux_device_sensor_key UNIQUE (device_id, sensor_key)
);

CREATE TABLE iot.device_telemetry_message (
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

CREATE UNIQUE INDEX ux_telemetry_message_identity ON iot.device_telemetry_message(device_id, boot_id, sequence);
CREATE INDEX ix_telemetry_latest ON iot.device_telemetry_message(device_id, observed_at DESC, id DESC);

CREATE TABLE iot.sensor_reading (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    device_sensor_id uuid NOT NULL REFERENCES iot.device_sensor(id),
    telemetry_message_id bigint CONSTRAINT fk_sensor_reading_telemetry_message REFERENCES iot.device_telemetry_message(id) ON DELETE RESTRICT,
    observed_at timestamptz NOT NULL,
    received_at timestamptz NOT NULL DEFAULT now(),
    value numeric(14,4) NOT NULL,
    quality text NOT NULL DEFAULT 'valid',
    raw_payload jsonb,
    CONSTRAINT ck_sensor_reading_quality CHECK (
        quality IN ('valid', 'suspect', 'invalid')
    )
);

CREATE INDEX ix_sensor_reading_sensor_observed
    ON iot.sensor_reading(device_sensor_id, observed_at DESC);

CREATE INDEX ix_sensor_reading_observed_brin
    ON iot.sensor_reading USING brin(observed_at);

CREATE INDEX ix_sensor_reading_message
    ON iot.sensor_reading(telemetry_message_id);

CREATE INDEX ix_sensor_reading_latest
    ON iot.sensor_reading(device_sensor_id, observed_at DESC, id DESC);

CREATE TABLE iot.device_command (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    device_id uuid NOT NULL REFERENCES iot.device(id),
    plant_id uuid REFERENCES garden.plant(id),
    requested_by_user_id uuid REFERENCES accounts.app_user(id),
    command_type text NOT NULL,
    source text NOT NULL DEFAULT 'user',
    parameters jsonb NOT NULL DEFAULT '{}'::jsonb,
    requested_duration_seconds integer,
    status text NOT NULL DEFAULT 'requested',
    requested_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL,
    completed_at timestamptz,
    CONSTRAINT ck_device_command_type_not_blank CHECK (btrim(command_type) <> ''),
    CONSTRAINT ck_device_command_source CHECK (source IN ('user', 'rule', 'system')),
    CONSTRAINT ck_device_command_status CHECK (
        status IN (
            'requested', 'accepted', 'published', 'received', 'running',
            'confirmed', 'rejected', 'timed_out', 'failed', 'cancelled'
        )
    ),
    CONSTRAINT ck_device_command_expiration CHECK (expires_at > requested_at),
    CONSTRAINT ck_device_command_duration CHECK (
        requested_duration_seconds IS NULL
        OR requested_duration_seconds BETWEEN 1 AND 1800
    )
);

CREATE INDEX ix_device_command_device_requested
    ON iot.device_command(device_id, requested_at DESC);

CREATE INDEX ix_device_command_pending
    ON iot.device_command(status, expires_at)
    WHERE status IN ('requested', 'accepted', 'published', 'received', 'running');

CREATE TABLE iot.device_command_event (
    id bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    command_id uuid NOT NULL REFERENCES iot.device_command(id) ON DELETE CASCADE,
    event_type text NOT NULL,
    occurred_at timestamptz NOT NULL DEFAULT now(),
    details jsonb,
    CONSTRAINT ck_device_command_event_type CHECK (
        event_type IN (
            'requested', 'accepted', 'published', 'received', 'started',
            'confirmed', 'rejected', 'timed_out', 'failed', 'cancelled'
        )
    )
);

CREATE INDEX ix_command_event_command_time
    ON iot.device_command_event(command_id, occurred_at);

CREATE TABLE garden.care_event (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id),
    performed_by_user_id uuid REFERENCES accounts.app_user(id),
    related_command_id uuid REFERENCES iot.device_command(id),
    care_type text NOT NULL,
    amount numeric(12,3),
    unit text,
    notes text,
    source text NOT NULL DEFAULT 'manual',
    occurred_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_care_event_type_not_blank CHECK (btrim(care_type) <> ''),
    CONSTRAINT ck_care_event_source CHECK (
        source IN ('manual', 'device', 'system')
    ),
    CONSTRAINT ck_care_event_amount CHECK (amount IS NULL OR amount >= 0),
    CONSTRAINT ck_care_event_amount_unit CHECK (
        (amount IS NULL AND unit IS NULL)
        OR (amount IS NOT NULL AND unit IS NOT NULL)
    )
);

CREATE INDEX ix_care_event_plant_occurred
    ON garden.care_event(plant_id, occurred_at DESC);

CREATE TABLE garden.task (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id),
    completed_by_care_event_id uuid REFERENCES garden.care_event(id),
    action_type text NOT NULL,
    title text NOT NULL,
    instructions text,
    source text NOT NULL DEFAULT 'user',
    status text NOT NULL DEFAULT 'pending',
    due_at timestamptz,
    completed_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_task_action_not_blank CHECK (btrim(action_type) <> ''),
    CONSTRAINT ck_task_title_not_blank CHECK (btrim(title) <> ''),
    CONSTRAINT ck_task_source CHECK (source IN ('user', 'rule', 'recommendation')),
    CONSTRAINT ck_task_status CHECK (
        status IN ('pending', 'completed', 'skipped', 'cancelled')
    )
);

CREATE INDEX ix_task_plant_status_due
    ON garden.task(plant_id, status, due_at);

-- ============================================================================
-- 6. GUIDANCE (IA, evaluaciones de salud y recomendaciones)
-- ============================================================================
CREATE TABLE guidance.ai_run (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid REFERENCES garden.plant(id),
    location_id uuid REFERENCES garden.location(id),
    purpose text NOT NULL,
    provider text NOT NULL,
    model text NOT NULL,
    model_version text,
    status text NOT NULL DEFAULT 'requested',
    confidence numeric(5,4),
    validated_result jsonb,
    context_snapshot_json jsonb,
    context_hash varchar(64),
    prompt_version varchar(64),
    context_version varchar(64),
    error_code text,
    requested_at timestamptz NOT NULL DEFAULT now(),
    completed_at timestamptz,
    CONSTRAINT ck_ai_run_purpose CHECK (
        purpose IN ('species_identification', 'diagnosis', 'follow_up', 'garden_evaluation')
    ),
    CONSTRAINT ck_ai_run_status CHECK (
        status IN ('requested', 'running', 'completed', 'failed', 'invalid_response')
    ),
    CONSTRAINT ck_ai_run_confidence CHECK (
        confidence IS NULL OR confidence BETWEEN 0 AND 1
    ),
    CONSTRAINT ck_ai_run_garden_evaluation_scope CHECK (
        purpose <> 'garden_evaluation' OR (plant_id IS NULL AND location_id IS NOT NULL)
    ),
    CONSTRAINT ck_ai_run_context_hash_not_blank CHECK (
        context_hash IS NULL OR btrim(context_hash) <> ''
    )
);

CREATE INDEX ix_ai_run_plant_requested
    ON guidance.ai_run(plant_id, requested_at DESC);

CREATE INDEX ix_ai_run_location_purpose_requested
    ON guidance.ai_run(location_id, purpose, requested_at DESC)
    WHERE location_id IS NOT NULL;

CREATE TABLE guidance.plant_condition (
    code varchar(64) PRIMARY KEY,
    display_name varchar(120) NOT NULL,
    kind varchar(24) NOT NULL,
    is_outbreak_eligible boolean NOT NULL DEFAULT false,
    visual_hint varchar(240) NOT NULL,
    affected_categories varchar(160) NOT NULL DEFAULT '',
    environment_scope varchar(64) NOT NULL DEFAULT '',
    preventive_tips text NOT NULL DEFAULT '',
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_plant_condition_code_not_blank CHECK (btrim(code) <> ''),
    CONSTRAINT ck_plant_condition_display_name_not_blank CHECK (btrim(display_name) <> ''),
    CONSTRAINT ck_plant_condition_kind CHECK (kind IN ('fungal', 'pest', 'abiotic'))
);

INSERT INTO guidance.plant_condition (
    code,
    display_name,
    kind,
    is_outbreak_eligible,
    visual_hint,
    affected_categories,
    environment_scope,
    preventive_tips
)
VALUES
    ('powdery_mildew', 'Oídio', 'fungal', true,
     'polvillo o felpa blanco-grisácea sobre hojas o tallos',
     'vegetable,aromatic,fruit,flower,indoor', 'outdoor,covered,indoor',
     E'Regá directo al sustrato sin mojar las hojas, preferentemente por la mañana.\nMejorá la ventilación y dejá espacio entre macetas para bajar la humedad estancada.\nRetirá las hojas muy afectadas con tijera limpia para frenar la propagación.'),
    ('downy_mildew', 'Mildiu', 'fungal', true,
     'manchas amarillas arriba y pelusa gris o violácea en el envés de las hojas',
     'vegetable,aromatic,fruit,flower', 'outdoor,covered',
     E'Evitá mojar el follaje y suspendé riegos si hubo lluvias recientes.\nAsegurá buena circulación de aire y luz natural en plantas de exterior o balcón.\nRevisá el envés de las hojas inferiores y quitá las que muestren manchas húmedas.'),
    ('rust', 'Roya', 'fungal', true,
     'pústulas o puntitos anaranjados, amarillos o color óxido en el envés de las hojas',
     'vegetable,aromatic,fruit,flower', 'outdoor,covered',
     E'Evitá el riego por aspersión y mantené seco el follaje durante la noche.\nRetirá hojas caídas o con pústulas anaranjadas y no las uses para compost.\nRevisá tus plantas cercanas cada 2 o 3 días mientras siga el clima húmedo.'),
    ('botrytis', 'Moho gris (Botrytis)', 'fungal', true,
     'podredumbre blanda cubierta por moho gris afelpado en flores, frutos o tallos',
     'vegetable,aromatic,fruit,flower,indoor', 'outdoor,covered,indoor',
     E'Retirá flores marchitas, frutos dañados y restos húmedos sobre el sustrato.\nVentilá bien el sector y reducí el exceso de humedad ambiental.\nEvitá encharcamientos y riegos tardíos en días frescos y nublados.'),
    ('leaf_spot', 'Mancha foliar', 'fungal', true,
     'manchas circulares marrones o negras, a veces con borde amarillo en las hojas',
     'vegetable,aromatic,fruit,flower,indoor', 'outdoor,covered,indoor',
     E'Regá solo la base de la planta para evitar salpicaduras entre hojas.\nRetirá hojas muy manchadas y limpiá la tijera después de podar.\nRevisá que el sustrato drene bien y evitá amontonar macetas.'),
    ('anthracnose', 'Antracnosis', 'fungal', true,
     'lesiones oscuras hundidas en hojas, tallos jóvenes o frutos',
     'vegetable,fruit,flower,indoor', 'outdoor,covered',
     E'Evitá mojar hojas y frutos al regar, sobre todo en jornadas cálidas y húmedas.\nQuitá partes dañadas y restos vegetales de la superficie de la maceta.\nMantené buena ventilación y separá ejemplares con lesiones visibles.'),
    ('sooty_mold', 'Fumagina (negrilla)', 'fungal', true,
     'capa negra parecida a hollín sobre hojas o tallos, a menudo pegajosa',
     'vegetable,aromatic,fruit,flower,indoor', 'outdoor,covered,indoor',
     E'Revisá brotes y envés de hojas: suele aparecer junto con pulgones, cochinillas o mosca blanca.\nLimpiá suavemente las hojas con un paño húmedo con agua limpia para recuperar luz.\nControlá la presencia de hormigas en tallos y mejorá la aireación.'),
    ('blight', 'Tizón foliar', 'fungal', true,
     'manchas oscuras irregulares que avanzan rápido y secan hojas y tallos',
     'vegetable,fruit', 'outdoor,covered',
     E'Revisá tomates, papas y hortalizas tras lluvias o noches húmedas.\nRetirá cuanto antes las hojas inferiores con manchas oscuras y evitá mojar el follaje.\nColocá acolchado seco sobre la tierra para evitar salpicaduras al regar.'),
    ('aphids', 'Pulgones', 'pest', true,
     'pequeños insectos blandos verdes, negros o amarillos agrupados en brotes tiernos',
     'vegetable,aromatic,fruit,flower,indoor,succulent', 'outdoor,covered,indoor',
     E'Revisá brotes nuevos, pimpollos y el envés de las hojas tiernas.\nSi ves pocos ejemplares, retiralos con agua a presión suave o un paño húmedo.\nEvitá excesos de fertilizante rico en nitrógeno y observá si suben hormigas.'),
    ('mealybugs', 'Cochinilla', 'pest', true,
     'copitos blancos algodonosos o escuditos marrones pegados en tallos y axilas',
     'vegetable,aromatic,fruit,flower,indoor,succulent', 'outdoor,covered,indoor',
     E'Inspeccioná axilas de hojas, tallos, nervaduras y base de suculentas o cactus.\nAislá preventivamente las plantas que muestren copos algodonosos o melaza pegajosa.\nRetirá ejemplares visibles de forma manual con un hisopo o paño húmedo.'),
    ('spider_mites', 'Arañuela roja', 'pest', true,
     'punteado amarillento o plateado muy fino en hojas y telarañas tenues en el envés',
     'vegetable,aromatic,fruit,flower,indoor,succulent', 'outdoor,covered,indoor',
     E'Revisá el envés de las hojas, especialmente en ambientes secos o días de mucho calor.\nAumentá la humedad ambiental si la especie lo tolera y limpiá el polvo de las hojas.\nEvitá el estrés hídrico prolongado y aislá plantas con telarañas finas.'),
    ('whiteflies', 'Mosca blanca', 'pest', true,
     'pequeños insectos blancos en el envés que revolotean al mover la planta',
     'vegetable,aromatic,fruit,flower,indoor', 'outdoor,covered,indoor',
     E'Sacudí suavemente las hojas y revisá el envés en busca de insectos blancos o escamas diminutas.\nMejorá la ventilación y revisá plantas recién traídas antes de juntarlas con las demás.\nLimpiá hojas pegajosas con agua para evitar que aparezca fumagina.'),
    ('thrips', 'Trips', 'pest', true,
     'manchas plateadas con puntitos negros diminutos y deformación en hojas o flores',
     'vegetable,aromatic,fruit,flower,indoor', 'outdoor,covered,indoor',
     E'Inspeccioná flores, brotes tiernos y envés de hojas en busca de manchas plateadas.\nRetirá flores muy dañadas y separá las plantas sospechosas de las sanas.\nMantené limpio el entorno de macetas y evitá el estrés por calor seco.'),
    ('leaf_miners', 'Minador de hojas', 'pest', true,
     'túneles o caminitos blanquecinos serpenteantes dibujados dentro de las hojas',
     'vegetable,aromatic,fruit,flower', 'outdoor,covered',
     E'Revisá hojas jóvenes de cítricos, tomates, acelga y aromáticas en busca de galerías claras.\nRetirá las hojas más afectadas para cortar el ciclo de la larva dentro del tejido.\nMantené revisiones semanales mientras continúen las temperaturas templadas.'),
    ('caterpillars_slugs', 'Orugas, babosas o caracoles', 'pest', true,
     'hojas comidas con agujeros irregulares, bordes mordidos o rastros brillantes',
     'vegetable,aromatic,fruit,flower', 'outdoor,covered',
     E'Revisá debajo de las macetas, bordes húmedos y envés de hojas al atardecer o tras la lluvia.\nRetirá manualmente orugas, babosas o caracoles y evitá dejar restos vegetales húmedos.\nRegá por la mañana para que la superficie del sustrato llegue seca a la noche.'),
    ('overwatering_root_rot', 'Exceso de riego o pudrición radicular', 'abiotic', false,
     'amarilleo generalizado, tallo blando u oscuro en la base o marchitez con tierra húmeda',
     '', '',
     E'Comprobá la humedad del sustrato en profundidad antes de volver a regar.\nVerificá que la maceta drene bien y vaciá el agua acumulada en el plato.'),
    ('underwatering', 'Déficit de riego o deshidratación', 'abiotic', false,
     'hojas decaídas, arrugadas o bordes secos con sustrato muy seco',
     '', '',
     E'Revisá la humedad del sustrato y rehidratá de forma gradual sin encharcar.\nAjustá la frecuencia de riego según el calor y la exposición de la planta.'),
    ('sunburn_heat_stress', 'Quemadura solar o estrés por calor', 'abiotic', false,
     'manchas secas blanquecinas o marrones en zonas expuestas al sol directo intenso',
     '', '',
     E'Protegé la planta del sol directo en las horas de mayor radiación.\nEvitá mojar las hojas al sol y revisá si necesita media sombra.'),
    ('cold_frost_damage', 'Daño por frío o helada', 'abiotic', false,
     'hojas oscurecidas, traslúcidas o quemadas tras noches frías',
     '', '',
     E'Resguardá las plantas sensibles durante madrugadas frías o con alerta de helada.\nEvitá podar de inmediato tejido afectado hasta confirmar qué brotes se recuperan.'),
    ('nutrient_deficiency', 'Carencia nutricional (clorosis)', 'abiotic', false,
     'hojas amarillentas con nervaduras verdes o crecimiento débil sin signos de plaga',
     '', '',
     E'Revisá cuándo renovaste el sustrato o abonaste por última vez.\nDescartá primero problemas de riego o drenaje antes de incorporar abono.')
ON CONFLICT (code) DO NOTHING;

CREATE TABLE guidance.health_assessment (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id),
    ai_run_id uuid REFERENCES guidance.ai_run(id),
    photo_id uuid REFERENCES garden.plant_photo(id) ON DELETE SET NULL,
    health_status text NOT NULL,
    summary text NOT NULL,
    source text NOT NULL,
    condition_label varchar(80),
    condition_code varchar(64) REFERENCES guidance.plant_condition(code) ON DELETE RESTRICT,
    trigger_code varchar(32),
    soil_moisture numeric(5,2),
    light_percent numeric(5,2),
    temperature_c numeric(5,2),
    confidence numeric(5,4),
    assessed_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_health_assessment_status CHECK (
        health_status IN ('healthy', 'recovering', 'stable', 'mild_stress', 'worsening', 'critical', 'unknown')
    ),
    CONSTRAINT ck_health_assessment_source CHECK (
        source IN ('human', 'rule', 'ai')
    ),
    CONSTRAINT ck_health_assessment_confidence CHECK (
        confidence IS NULL OR confidence BETWEEN 0 AND 1
    ),
    CONSTRAINT ck_health_assessment_trigger CHECK (
        trigger_code IS NULL OR trigger_code IN ('registration', 'sensor', 'photo_diagnosis')
    )
);

CREATE INDEX ix_health_assessment_plant_time
    ON guidance.health_assessment(plant_id, assessed_at DESC);

CREATE INDEX ix_health_assessment_photo_id
    ON guidance.health_assessment(photo_id);

CREATE UNIQUE INDEX ux_health_assessment_registration
    ON guidance.health_assessment(plant_id)
    WHERE trigger_code = 'registration';

CREATE INDEX ix_health_assessment_condition_time
    ON guidance.health_assessment(condition_code, assessed_at DESC)
    WHERE condition_code IS NOT NULL;

CREATE TABLE guidance.infection_outbreak (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    locality_georef_id varchar(64) NOT NULL,
    province_georef_id varchar(64) NOT NULL,
    locality_name varchar(160) NOT NULL,
    province_name varchar(120) NOT NULL,
    condition_code varchar(64) NOT NULL
        REFERENCES guidance.plant_condition(code) ON DELETE RESTRICT,
    affected_users_count integer NOT NULL,
    cases_count integer NOT NULL,
    primary_species_name varchar(160),
    weather_context varchar(240),
    status varchar(24) NOT NULL DEFAULT 'active',
    window_start timestamptz NOT NULL,
    detected_at timestamptz NOT NULL DEFAULT now(),
    last_case_at timestamptz NOT NULL DEFAULT now(),
    expires_at timestamptz NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_infection_outbreak_locality_not_blank CHECK (
        btrim(locality_georef_id) <> '' AND btrim(locality_name) <> ''
    ),
    CONSTRAINT ck_infection_outbreak_province_not_blank CHECK (
        btrim(province_georef_id) <> '' AND btrim(province_name) <> ''
    ),
    CONSTRAINT ck_infection_outbreak_counts CHECK (
        affected_users_count >= 1 AND cases_count >= affected_users_count
    ),
    CONSTRAINT ck_infection_outbreak_status CHECK (
        status IN ('active', 'expired')
    ),
    CONSTRAINT ck_infection_outbreak_dates CHECK (
        expires_at > window_start
    )
);

CREATE UNIQUE INDEX ux_infection_outbreak_active_locality_condition
    ON guidance.infection_outbreak(locality_georef_id, condition_code)
    WHERE status = 'active';

CREATE INDEX ix_infection_outbreak_status_expires
    ON guidance.infection_outbreak(status, expires_at);

CREATE INDEX ix_infection_outbreak_locality_status_time
    ON guidance.infection_outbreak(locality_georef_id, status, last_case_at DESC);

CREATE TABLE guidance.recommendation (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id),
    health_assessment_id uuid REFERENCES guidance.health_assessment(id),
    priority text NOT NULL,
    action_type text NOT NULL,
    reason text NOT NULL,
    evidence_summary text,
    evidence jsonb,
    instructions text,
    status text NOT NULL DEFAULT 'active',
    review_after timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_recommendation_priority CHECK (
        priority IN ('informational', 'attention', 'urgent')
    ),
    CONSTRAINT ck_recommendation_action_not_blank CHECK (btrim(action_type) <> ''),
    CONSTRAINT ck_recommendation_status CHECK (
        status IN ('active', 'accepted', 'dismissed', 'completed', 'expired')
    )
);

CREATE INDEX ix_recommendation_plant_status_time
    ON guidance.recommendation(plant_id, status, created_at DESC);

CREATE TABLE guidance.evaluation_feedback (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    evaluation_id uuid NOT NULL REFERENCES guidance.ai_run(id) ON DELETE CASCADE,
    author_user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE RESTRICT,
    location_id uuid NOT NULL REFERENCES garden.location(id) ON DELETE RESTRICT,
    plant_id uuid REFERENCES garden.plant(id) ON DELETE CASCADE,
    usefulness varchar(32),
    action_taken varchar(32),
    observation varchar(500),
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_evaluation_feedback_usefulness CHECK (
        usefulness IS NULL OR usefulness IN ('useful', 'partial', 'not_useful', 'unsure')
    ),
    CONSTRAINT ck_evaluation_feedback_action_taken CHECK (
        action_taken IS NULL OR action_taken IN ('all', 'some', 'none', 'not_yet')
    ),
    CONSTRAINT ck_evaluation_feedback_observation_not_blank CHECK (
        observation IS NULL OR btrim(observation) <> ''
    ),
    CONSTRAINT ck_evaluation_feedback_has_content CHECK (
        usefulness IS NOT NULL
        OR action_taken IS NOT NULL
        OR (observation IS NOT NULL AND btrim(observation) <> '')
    )
);

CREATE UNIQUE INDEX ux_evaluation_feedback_plant
    ON guidance.evaluation_feedback(evaluation_id, author_user_id, plant_id)
    WHERE plant_id IS NOT NULL;

CREATE UNIQUE INDEX ux_evaluation_feedback_garden
    ON guidance.evaluation_feedback(evaluation_id, author_user_id)
    WHERE plant_id IS NULL;

CREATE INDEX ix_evaluation_feedback_plant_updated
    ON guidance.evaluation_feedback(plant_id, updated_at DESC)
    WHERE plant_id IS NOT NULL;

CREATE INDEX ix_evaluation_feedback_location_updated
    ON guidance.evaluation_feedback(location_id, updated_at DESC);

CREATE INDEX ix_evaluation_feedback_evaluation
    ON guidance.evaluation_feedback(evaluation_id);

-- Se crea después de guidance.health_assessment por su FK hacia hitos clínicos.
CREATE TABLE garden.plant_observation (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    plant_id uuid NOT NULL REFERENCES garden.plant(id) ON DELETE CASCADE,
    health_assessment_id uuid NOT NULL REFERENCES guidance.health_assessment(id) ON DELETE CASCADE,
    author_user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE RESTRICT,
    note varchar(500) NOT NULL,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_plant_observation_note CHECK (btrim(note) <> '')
);

CREATE INDEX ix_plant_observation_assessment_time
    ON garden.plant_observation(health_assessment_id, created_at);

CREATE INDEX ix_plant_observation_author_user_id
    ON garden.plant_observation(author_user_id);

CREATE INDEX ix_plant_observation_plant_id
    ON garden.plant_observation(plant_id);

CREATE TABLE guidance.api_usage_dailies (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    api_name varchar(100) NOT NULL,
    date date NOT NULL,
    request_count integer NOT NULL DEFAULT 0,
    CONSTRAINT uq_api_usage_dailies_api_name_date UNIQUE (api_name, date)
);

-- ============================================================================
-- 7. INBOX (Centro de notificaciones, Web Push, preferencias y Telegram)
-- ============================================================================
CREATE TABLE inbox.push_subscription (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE CASCADE,
    endpoint text NOT NULL,
    p256dh text NOT NULL,
    auth text NOT NULL,
    user_agent text,
    created_at timestamptz NOT NULL DEFAULT now(),
    last_used_at timestamptz,
    CONSTRAINT ux_push_subscription_endpoint UNIQUE (endpoint)
);

CREATE INDEX ix_push_subscription_user
    ON inbox.push_subscription(user_id);

CREATE TABLE inbox.notification_preferences (
    user_id uuid PRIMARY KEY REFERENCES accounts.app_user(id) ON DELETE CASCADE,
    telegram_enabled boolean NOT NULL DEFAULT false,
    email_enabled boolean NOT NULL DEFAULT true,
    quiet_hours_enabled boolean NOT NULL DEFAULT true,
    quiet_from time NOT NULL DEFAULT '22:00:00',
    quiet_to time NOT NULL DEFAULT '08:00:00',
    urgent_override boolean NOT NULL DEFAULT true,
    created_at timestamptz NOT NULL DEFAULT now(),
    updated_at timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE inbox.notification_category_preference (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES inbox.notification_preferences(user_id) ON DELETE CASCADE,
    category text NOT NULL,
    push_enabled boolean NOT NULL DEFAULT true,
    email_enabled boolean NOT NULL DEFAULT false,
    telegram_enabled boolean NOT NULL DEFAULT false,
    updated_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_notification_category_preference_category CHECK (
        category IN (
            'weather',
            'plant_risks',
            'watering',
            'maintenance',
            'sensors',
            'weekly_summary'
        )
    ),
    CONSTRAINT ux_notification_category_preference_user_category UNIQUE (user_id, category)
);

CREATE INDEX ix_notification_category_preference_user
    ON inbox.notification_category_preference(user_id);

-- TABLA EN PLURAL: inbox.notifications
CREATE TABLE inbox.notifications (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id uuid NOT NULL REFERENCES accounts.app_user(id) ON DELETE RESTRICT,
    title text NOT NULL,
    body text NOT NULL,
    kind text NOT NULL,
    target_id uuid,
    icon text NOT NULL,
    action_label text,
    source_type text NOT NULL,
    source_id uuid,
    priority text NOT NULL DEFAULT 'normal',
    sent_via_push boolean NOT NULL DEFAULT false,
    sent_via_telegram boolean NOT NULL DEFAULT false,
    telegram_sent_at timestamptz,
    telegram_attempts integer NOT NULL DEFAULT 0,
    telegram_last_error text,
    sent_via_email boolean NOT NULL DEFAULT false,
    email_sent_at timestamptz,
    email_attempts integer NOT NULL DEFAULT 0,
    email_last_error text,
    read_at timestamptz,
    resolved_at timestamptz,
    expected_at timestamptz,
    created_at timestamptz NOT NULL DEFAULT now(),
    CONSTRAINT ck_notification_title_not_blank CHECK (btrim(title) <> ''),
    CONSTRAINT ck_notification_body_not_blank CHECK (btrim(body) <> ''),
    CONSTRAINT ck_notification_icon_not_blank CHECK (btrim(icon) <> ''),
    CONSTRAINT ck_notification_kind CHECK (kind IN ('plant', 'device', 'general')),
    CONSTRAINT ck_notification_target CHECK (
        (kind = 'plant' AND target_id IS NOT NULL)
        OR (kind = 'device' AND target_id IS NOT NULL)
        OR (kind = 'general' AND target_id IS NULL)
    ),
    CONSTRAINT ck_notification_source_type CHECK (
        source_type IN ('task', 'sensor', 'diagnosis', 'weather', 'system', 'outbreak')
    ),
    CONSTRAINT ck_notification_priority CHECK (
        priority IN ('normal', 'urgent')
    ),
    CONSTRAINT ck_notification_action_label CHECK (
        action_label IS NULL OR btrim(action_label) <> ''
    ),
    CONSTRAINT ck_notification_telegram_attempts CHECK (telegram_attempts >= 0),
    CONSTRAINT ck_notification_email_attempts CHECK (email_attempts >= 0)
);

CREATE INDEX ix_notification_user_created
    ON inbox.notifications (user_id, created_at DESC);

CREATE INDEX ix_notification_user_unread
    ON inbox.notifications (user_id)
    WHERE read_at IS NULL;

CREATE INDEX ix_notification_telegram_pending
    ON inbox.notifications (user_id, created_at DESC)
    WHERE resolved_at IS NULL
      AND sent_via_telegram = false
      AND telegram_attempts < 3;

CREATE INDEX ix_notification_email_pending
    ON inbox.notifications (user_id, created_at DESC)
    WHERE resolved_at IS NULL
      AND sent_via_email = false
      AND email_attempts < 3;

CREATE INDEX ix_notification_user_email_sent
    ON inbox.notifications (user_id, email_sent_at DESC)
    WHERE sent_via_email = true
      AND email_sent_at IS NOT NULL;

CREATE UNIQUE INDEX ux_notification_user_source
    ON inbox.notifications (user_id, source_type, source_id)
    WHERE source_id IS NOT NULL;

CREATE UNIQUE INDEX ux_notification_active_weather_forecast
    ON inbox.notifications (target_id, expected_at)
    WHERE source_type = 'weather'
      AND expected_at IS NOT NULL
      AND resolved_at IS NULL;

-- ============================================================================
-- COMENTARIOS DE DOMINIO Y REGLAS DE NEGOCIO
-- ============================================================================
COMMENT ON COLUMN accounts.app_user.password_hash IS
    'Hash de contraseña. Nunca debe contener la contraseña en texto plano.';
COMMENT ON COLUMN accounts.app_user.plan_tier IS
    'Campo reservado para planes. En esta etapa dispositivos no restringe el acceso por premium/freemium.';
COMMENT ON COLUMN accounts.app_user.telegram_chat_id IS
    'Identificador del chat privado de Telegram vinculado a la cuenta.';
COMMENT ON COLUMN accounts.app_user.telegram_link_code IS
    'Código temporal de un solo uso para vincular el bot mediante /start <código>.';
COMMENT ON TABLE garden.location IS
    'Domicilios del usuario. Provincia, localidad y coordenadas se normalizan con Georef antes de persistir.';
COMMENT ON COLUMN garden.location.province_georef_id IS
    'Identificador oficial de provincia devuelto por Georef.';
COMMENT ON COLUMN garden.location.locality_georef_id IS
    'Identificador oficial de localidad devuelto por Georef.';
COMMENT ON COLUMN garden.location.latitude IS
    'Latitud del centroide de la localidad devuelto por Georef.';
COMMENT ON COLUMN garden.location.longitude IS
    'Longitud del centroide de la localidad devuelto por Georef.';
COMMENT ON TABLE garden.location_area IS
    'Sector dentro de un domicilio, por ejemplo Patio delantero, Patio trasero, Balcón o Living.';
COMMENT ON TABLE iot.device_command IS
    'Una solicitud aceptada no implica ejecución física confirmada.';
COMMENT ON TABLE iot.device_command_event IS
    'Historial auditable de transiciones y confirmaciones del dispositivo.';
COMMENT ON TABLE inbox.notifications IS
    'Bandeja de entrada unificada de notificaciones (Web Push, Telegram, Email y centro de alertas in-app).';
COMMENT ON TABLE inbox.push_subscription IS
    'Suscripciones Web Push (VAPID) por dispositivo/navegador.';
COMMENT ON TABLE inbox.notification_preferences IS
    'Preferencias generales de canales y horario tranquilo por usuario para Web Push, Email y Bot de Telegram.';
COMMENT ON TABLE inbox.notification_category_preference IS
    'Matriz de canales habilitados por categoría de alerta para cada usuario.';
COMMENT ON TABLE garden.plant_observation IS
    'Observaciones escritas por el usuario sobre hitos del historial clínico de una planta.';
COMMENT ON TABLE guidance.evaluation_feedback IS
    'Feedback estructurado del propietario sobre evaluaciones previas (por planta o jardín completo) reutilizado como contexto en consultas siguientes.';
COMMENT ON COLUMN guidance.ai_run.context_snapshot_json IS
    'Resumen mínimo del contexto enviado al modelo para trazabilidad (sin imágenes base64 ni tokens).';
COMMENT ON COLUMN guidance.ai_run.context_hash IS
    'Hash SHA-256 del contexto canónico y versiones de prompt/contexto para cacheo determinista de evaluaciones.';
COMMENT ON TABLE guidance.plant_condition IS
    'Catálogo normalizado de las 20 afecciones visuales más comunes (15 contagiosas/plagas y 5 abióticas no contagiosas).';
COMMENT ON COLUMN guidance.health_assessment.condition_code IS
    'Código normalizado opcional de la posible afección visual detectada (FK a guidance.plant_condition). NULL si no se detecta o no es concluyente.';
COMMENT ON TABLE guidance.infection_outbreak IS
    'Resumen agregado y anónimo de focos comunitarios por localidad y afección. Nunca almacena IDs de usuarios, plantas ni direcciones.';

COMMIT;
