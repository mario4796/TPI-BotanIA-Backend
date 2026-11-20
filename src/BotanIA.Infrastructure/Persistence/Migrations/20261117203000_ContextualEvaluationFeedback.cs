using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIADbContext))]
[Migration("20261117203000_ContextualEvaluationFeedback")]
public partial class ContextualEvaluationFeedback : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
                IF to_regclass('guidance.ai_run') IS NOT NULL THEN
                    ALTER TABLE guidance.ai_run
                        ADD COLUMN IF NOT EXISTS location_id uuid REFERENCES garden.location(id) ON DELETE RESTRICT,
                        ADD COLUMN IF NOT EXISTS context_snapshot_json jsonb,
                        ADD COLUMN IF NOT EXISTS context_hash varchar(64),
                        ADD COLUMN IF NOT EXISTS prompt_version varchar(64),
                        ADD COLUMN IF NOT EXISTS context_version varchar(64);

                    ALTER TABLE guidance.ai_run
                        DROP CONSTRAINT IF EXISTS ck_ai_run_purpose;
                    ALTER TABLE guidance.ai_run
                        ADD CONSTRAINT ck_ai_run_purpose
                        CHECK (purpose IN ('species_identification', 'diagnosis', 'follow_up', 'garden_evaluation'));

                    ALTER TABLE guidance.ai_run
                        DROP CONSTRAINT IF EXISTS ck_ai_run_garden_evaluation_scope;
                    ALTER TABLE guidance.ai_run
                        ADD CONSTRAINT ck_ai_run_garden_evaluation_scope
                        CHECK (purpose <> 'garden_evaluation' OR (plant_id IS NULL AND location_id IS NOT NULL));

                    ALTER TABLE guidance.ai_run
                        DROP CONSTRAINT IF EXISTS ck_ai_run_context_hash_not_blank;
                    ALTER TABLE guidance.ai_run
                        ADD CONSTRAINT ck_ai_run_context_hash_not_blank
                        CHECK (context_hash IS NULL OR btrim(context_hash) <> '');

                    CREATE INDEX IF NOT EXISTS ix_ai_run_location_purpose_requested
                        ON guidance.ai_run(location_id, purpose, requested_at DESC)
                        WHERE location_id IS NOT NULL;
                END IF;
            END $$;

            CREATE TABLE IF NOT EXISTS guidance.evaluation_feedback (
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

            CREATE UNIQUE INDEX IF NOT EXISTS ux_evaluation_feedback_plant
                ON guidance.evaluation_feedback(evaluation_id, author_user_id, plant_id)
                WHERE plant_id IS NOT NULL;

            CREATE UNIQUE INDEX IF NOT EXISTS ux_evaluation_feedback_garden
                ON guidance.evaluation_feedback(evaluation_id, author_user_id)
                WHERE plant_id IS NULL;

            CREATE INDEX IF NOT EXISTS ix_evaluation_feedback_plant_updated
                ON guidance.evaluation_feedback(plant_id, updated_at DESC)
                WHERE plant_id IS NOT NULL;

            CREATE INDEX IF NOT EXISTS ix_evaluation_feedback_location_updated
                ON guidance.evaluation_feedback(location_id, updated_at DESC);

            CREATE INDEX IF NOT EXISTS ix_evaluation_feedback_evaluation
                ON guidance.evaluation_feedback(evaluation_id);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP TABLE IF EXISTS guidance.evaluation_feedback;

            DO $$
            BEGIN
                IF to_regclass('guidance.ai_run') IS NOT NULL THEN
                    DROP INDEX IF EXISTS guidance.ix_ai_run_location_purpose_requested;
                    ALTER TABLE guidance.ai_run
                        DROP CONSTRAINT IF EXISTS ck_ai_run_context_hash_not_blank,
                        DROP CONSTRAINT IF EXISTS ck_ai_run_garden_evaluation_scope,
                        DROP CONSTRAINT IF EXISTS ck_ai_run_purpose;

                    DELETE FROM guidance.ai_run WHERE purpose = 'garden_evaluation';

                    ALTER TABLE guidance.ai_run
                        ADD CONSTRAINT ck_ai_run_purpose
                        CHECK (purpose IN ('species_identification', 'diagnosis', 'follow_up'));

                    ALTER TABLE guidance.ai_run
                        DROP COLUMN IF EXISTS context_version,
                        DROP COLUMN IF EXISTS prompt_version,
                        DROP COLUMN IF EXISTS context_hash,
                        DROP COLUMN IF EXISTS context_snapshot_json,
                        DROP COLUMN IF EXISTS location_id;
                END IF;
            END $$;
            """);
    }
}
