BEGIN;

ALTER TABLE garden.plant
    ADD COLUMN IF NOT EXISTS seedling_started_at timestamptz,
    ADD COLUMN IF NOT EXISTS cotyledons_unfolded_at timestamptz,
    ADD COLUMN IF NOT EXISTS true_leaves_appeared_at timestamptz,
    ADD COLUMN IF NOT EXISTS stem_hardened_at timestamptz,
    ADD COLUMN IF NOT EXISTS transplanted_at timestamptz;

ALTER TABLE inbox.notifications
    ADD COLUMN IF NOT EXISTS expected_at timestamptz;

CREATE UNIQUE INDEX IF NOT EXISTS ux_notification_active_weather_forecast
    ON inbox.notifications (target_id, expected_at)
    WHERE source_type = 'weather'
      AND expected_at IS NOT NULL
      AND resolved_at IS NULL;

COMMIT;
