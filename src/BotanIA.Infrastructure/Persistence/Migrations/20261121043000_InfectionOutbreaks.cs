using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotanIA.Infrastructure.Persistence.Migrations;

[DbContext(typeof(BotanIADbContext))]
[Migration("20261121043000_InfectionOutbreaks")]
public partial class InfectionOutbreaks : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            CREATE TABLE IF NOT EXISTS guidance.plant_condition (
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
            ON CONFLICT (code) DO UPDATE SET
                display_name = EXCLUDED.display_name,
                kind = EXCLUDED.kind,
                is_outbreak_eligible = EXCLUDED.is_outbreak_eligible,
                visual_hint = EXCLUDED.visual_hint,
                affected_categories = EXCLUDED.affected_categories,
                environment_scope = EXCLUDED.environment_scope,
                preventive_tips = EXCLUDED.preventive_tips,
                updated_at = now();

            DO $$
            BEGIN
                IF to_regclass('guidance.health_assessment') IS NOT NULL THEN
                    ALTER TABLE guidance.health_assessment
                        ADD COLUMN IF NOT EXISTS condition_code varchar(64)
                            REFERENCES guidance.plant_condition(code) ON DELETE RESTRICT;

                    CREATE INDEX IF NOT EXISTS ix_health_assessment_condition_time
                        ON guidance.health_assessment(condition_code, assessed_at DESC)
                        WHERE condition_code IS NOT NULL;
                END IF;
            END $$;

            CREATE TABLE IF NOT EXISTS guidance.infection_outbreak (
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

            CREATE UNIQUE INDEX IF NOT EXISTS ux_infection_outbreak_active_locality_condition
                ON guidance.infection_outbreak(locality_georef_id, condition_code)
                WHERE status = 'active';

            CREATE INDEX IF NOT EXISTS ix_infection_outbreak_status_expires
                ON guidance.infection_outbreak(status, expires_at);

            CREATE INDEX IF NOT EXISTS ix_infection_outbreak_locality_status_time
                ON guidance.infection_outbreak(locality_georef_id, status, last_case_at DESC);

            DO $$
            BEGIN
                IF to_regclass('inbox.notifications') IS NOT NULL THEN
                    ALTER TABLE inbox.notifications
                        DROP CONSTRAINT IF EXISTS ck_notification_source_type;
                    ALTER TABLE inbox.notifications
                        ADD CONSTRAINT ck_notification_source_type
                        CHECK (source_type IN ('task', 'sensor', 'diagnosis', 'weather', 'system', 'outbreak'));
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
                IF to_regclass('inbox.notifications') IS NOT NULL THEN
                    DELETE FROM inbox.notifications WHERE source_type = 'outbreak';
                    ALTER TABLE inbox.notifications
                        DROP CONSTRAINT IF EXISTS ck_notification_source_type;
                    ALTER TABLE inbox.notifications
                        ADD CONSTRAINT ck_notification_source_type
                        CHECK (source_type IN ('task', 'sensor', 'diagnosis', 'weather', 'system'));
                END IF;
            END $$;

            DROP TABLE IF EXISTS guidance.infection_outbreak;

            DO $$
            BEGIN
                IF to_regclass('guidance.health_assessment') IS NOT NULL THEN
                    DROP INDEX IF EXISTS guidance.ix_health_assessment_condition_time;
                    ALTER TABLE guidance.health_assessment
                        DROP COLUMN IF EXISTS condition_code;
                END IF;
            END $$;

            DROP TABLE IF EXISTS guidance.plant_condition;
            """);
    }
}
