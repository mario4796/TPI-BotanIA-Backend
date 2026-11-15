ALTER TABLE store.orders
    ADD COLUMN IF NOT EXISTS shipping_address text NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS shipping_postal_code varchar(20) NOT NULL DEFAULT '',
    ADD COLUMN IF NOT EXISTS shipping_distance_km decimal(10, 2),
    ADD COLUMN IF NOT EXISTS shipping_amount decimal(10, 2) NOT NULL DEFAULT 0
        CHECK (shipping_amount >= 0);
