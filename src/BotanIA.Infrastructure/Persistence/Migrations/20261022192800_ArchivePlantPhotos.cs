using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIA.Infrastructure.Persistence.BotanIADbContext))]
[Migration("20261022192800_ArchivePlantPhotos")]
public partial class ArchivePlantPhotos : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "archived_at",
            schema: "garden",
            table: "plant_photo",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "health_status",
            schema: "garden",
            table: "plant_photo",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "health_summary",
            schema: "garden",
            table: "plant_photo",
            type: "text",
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE garden.plant_photo
            SET health_status = 'healthy',
                health_summary = 'Estado inicial al registrar la planta.'
            WHERE kind = 'profile';

            DO $$
            BEGIN
                IF to_regclass('guidance.health_assessment') IS NOT NULL
                   AND to_regclass('guidance.ai_run') IS NOT NULL THEN
                    EXECUTE $sql$
                        UPDATE garden.plant_photo AS photo
                        SET health_status = assessment.health_status,
                            health_summary = assessment.summary
                        FROM guidance.health_assessment AS assessment
                        JOIN guidance.ai_run AS run ON run.id = assessment.ai_run_id
                        WHERE photo.kind = 'diagnosis'
                          AND photo.plant_id = assessment.plant_id
                          AND run.purpose = 'follow_up'
                          AND COALESCE(
                                run.validated_result ->> 'CurrentPhotoStorageKey',
                                run.validated_result ->> 'currentPhotoStorageKey') = photo.storage_key
                    $sql$;
                END IF;
            END $$;
            """);

    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "health_summary",
            schema: "garden",
            table: "plant_photo");

        migrationBuilder.DropColumn(
            name: "health_status",
            schema: "garden",
            table: "plant_photo");

        migrationBuilder.DropColumn(
            name: "archived_at",
            schema: "garden",
            table: "plant_photo");
    }
}
