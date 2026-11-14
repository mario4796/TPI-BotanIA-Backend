-- ============================================================================
-- Migración incremental idempotente: Bot de Telegram y Preferencias de Aviso
-- Ejecutar sobre una base local o remota ya existente que no se recrea desde 0.
-- No borra ni modifica datos existentes.
-- ============================================================================

BEGIN;

-- 1. Columnas e índices faltantes en accounts.app_user
ALTER TABLE accounts.app_user
    ADD COLUMN IF NOT EXISTS telegram_chat_id bigint,
    ADD COLUMN IF NOT EXISTS telegram_username text,
    ADD COLUMN IF NOT EXISTS telegram_link_code text,
    ADD COLUMN IF NOT EXISTS telegram_link_expires_at timestamptz,
    ADD COLUMN IF NOT EXISTS telegram_linked_at timestamptz;

CREATE UNIQUE INDEX IF NOT EXISTS ux_app_user_telegram_chat_id
    ON accounts.app_user(telegram_chat_id)
    WHERE telegram_chat_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS ix_app_user_telegram_link_code
    ON accounts.app_user(telegram_link_code)
    WHERE telegram_link_code IS NOT NULL;

-- 2. Preferencias generales y por categoría en inbox
CREATE TABLE IF NOT EXISTS inbox.notification_preferences (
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

CREATE TABLE IF NOT EXISTS inbox.notification_category_preference (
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

CREATE INDEX IF NOT EXISTS ix_notification_category_preference_user
    ON inbox.notification_category_preference(user_id);

-- 3. Seguimiento de entrega por Telegram en inbox.notifications
ALTER TABLE inbox.notifications
    ADD COLUMN IF NOT EXISTS sent_via_push boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS sent_via_telegram boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS telegram_sent_at timestamptz,
    ADD COLUMN IF NOT EXISTS telegram_attempts integer NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS telegram_last_error text;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1
        FROM pg_constraint
        WHERE conname = 'ck_notification_telegram_attempts'
          AND conrelid = 'inbox.notifications'::regclass
    ) THEN
        ALTER TABLE inbox.notifications
            ADD CONSTRAINT ck_notification_telegram_attempts CHECK (telegram_attempts >= 0);
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS ix_notification_telegram_pending
    ON inbox.notifications (user_id, created_at DESC)
    WHERE resolved_at IS NULL
      AND sent_via_telegram = false
      AND telegram_attempts < 3;

COMMIT;
