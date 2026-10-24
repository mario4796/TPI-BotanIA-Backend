using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIA.Infrastructure.Persistence.BotanIADbContext))]
[Migration("20261023120000_AddPlantTrendStatuses")]
public partial class AddPlantTrendStatuses : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
                IF to_regclass('guidance.health_assessment') IS NOT NULL THEN
                    ALTER TABLE guidance.health_assessment
                        DROP CONSTRAINT IF EXISTS ck_health_assessment_status;
                    ALTER TABLE guidance.health_assessment
                        ADD CONSTRAINT ck_health_assessment_status
                        CHECK (health_status IN (
                            'healthy', 'recovering', 'stable', 'mild_stress',
                            'worsening', 'critical', 'unknown'));
                END IF;
            END $$;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
                IF to_regclass('garden.plant_photo') IS NOT NULL THEN
                    UPDATE garden.plant_photo
                    SET health_status = CASE health_status
                        WHEN 'recovering' THEN 'mild_stress'
                        WHEN 'stable' THEN 'healthy'
                        WHEN 'worsening' THEN 'mild_stress'
                        ELSE health_status
                    END;
                END IF;
                IF to_regclass('guidance.health_assessment') IS NOT NULL THEN
                    UPDATE guidance.health_assessment
                    SET health_status = CASE health_status
                        WHEN 'recovering' THEN 'mild_stress'
                        WHEN 'stable' THEN 'healthy'
                        WHEN 'worsening' THEN 'mild_stress'
                        ELSE health_status
                    END;
                    ALTER TABLE guidance.health_assessment
                        DROP CONSTRAINT IF EXISTS ck_health_assessment_status;
                    ALTER TABLE guidance.health_assessment
                        ADD CONSTRAINT ck_health_assessment_status
                        CHECK (health_status IN ('healthy', 'mild_stress', 'critical', 'unknown'));
                END IF;
            END $$;
            """);
    }
}
