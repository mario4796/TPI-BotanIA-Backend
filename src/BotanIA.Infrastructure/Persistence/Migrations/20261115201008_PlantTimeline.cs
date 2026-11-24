using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace BotanIA.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlantTimeline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_notification_user_created",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.AddColumn<int>(
                name: "base_watering_interval_hours",
                schema: "garden",
                table: "species",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "watering_criterion",
                schema: "garden",
                table: "species",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "watering_demand",
                schema: "garden",
                table: "species",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "calculated_watering_interval_hours",
                schema: "garden",
                table: "plant",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cotyledons_unfolded_at",
                schema: "garden",
                table: "plant",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "seedling_started_at",
                schema: "garden",
                table: "plant",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "stem_hardened_at",
                schema: "garden",
                table: "plant",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "transplanted_at",
                schema: "garden",
                table: "plant",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "true_leaves_appeared_at",
                schema: "garden",
                table: "plant",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "watering_source",
                schema: "garden",
                table: "plant",
                type: "text",
                nullable: false,
                defaultValue: "catalog");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "expected_at",
                schema: "inbox",
                table: "notifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "sent_via_push",
                schema: "inbox",
                table: "notifications",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "sent_via_telegram",
                schema: "inbox",
                table: "notifications",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "telegram_attempts",
                schema: "inbox",
                table: "notifications",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "telegram_last_error",
                schema: "inbox",
                table: "notifications",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "telegram_sent_at",
                schema: "inbox",
                table: "notifications",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "condition_label",
                schema: "guidance",
                table: "health_assessment",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "light_percent",
                schema: "guidance",
                table: "health_assessment",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "photo_id",
                schema: "guidance",
                table: "health_assessment",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "soil_moisture",
                schema: "guidance",
                table: "health_assessment",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "temperature_c",
                schema: "guidance",
                table: "health_assessment",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "trigger_code",
                schema: "guidance",
                table: "health_assessment",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "role",
                schema: "accounts",
                table: "app_user",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "telegram_linked_at",
                schema: "accounts",
                table: "app_user",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "telegram_username",
                schema: "accounts",
                table: "app_user",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "api_usage_dailies",
                schema: "guidance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    request_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_api_usage_dailies", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "interest_item",
                schema: "garden",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    common_name = table.Column<string>(type: "text", nullable: false),
                    scientific_name = table.Column<string>(type: "text", nullable: true),
                    category = table.Column<string>(type: "text", nullable: true),
                    confidence = table.Column<string>(type: "text", nullable: false, defaultValue: "baja"),
                    habit = table.Column<string>(type: "text", nullable: true),
                    visual_diagnosis = table.Column<string>(type: "text", nullable: true),
                    water_demand = table.Column<string>(type: "text", nullable: false, defaultValue: "desconocida"),
                    recommended_light = table.Column<string>(type: "text", nullable: true),
                    recommended_substrate = table.Column<string>(type: "text", nullable: true),
                    watering_criteria = table.Column<string>(type: "text", nullable: true),
                    warnings = table.Column<string[]>(type: "text[]", nullable: false, defaultValueSql: "'{}'::text[]"),
                    photo_storage_key = table.Column<string>(type: "text", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_interest_item", x => x.id);
                    table.CheckConstraint("ck_interest_item_common_name_not_blank", "btrim(common_name) <> ''");
                    table.CheckConstraint("ck_interest_item_confidence", "confidence IN ('alta', 'media', 'baja')");
                    table.CheckConstraint("ck_interest_item_water_demand", "water_demand IN ('baja', 'media', 'alta', 'desconocida')");
                    table.ForeignKey(
                        name: "fk_interest_item_app_user_owner_user_id",
                        column: x => x.owner_user_id,
                        principalSchema: "accounts",
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notification_preferences",
                schema: "inbox",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    telegram_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    email_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    quiet_hours_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    quiet_from = table.Column<TimeOnly>(type: "time without time zone", nullable: false, defaultValue: new TimeOnly(22, 0, 0)),
                    quiet_to = table.Column<TimeOnly>(type: "time without time zone", nullable: false, defaultValue: new TimeOnly(8, 0, 0)),
                    urgent_override = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_preferences", x => x.user_id);
                    table.ForeignKey(
                        name: "fk_notification_preferences_app_user_user_id",
                        column: x => x.user_id,
                        principalSchema: "accounts",
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "nursery",
                schema: "garden",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    address_line = table.Column<string>(type: "text", nullable: false),
                    latitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    longitude = table.Column<decimal>(type: "numeric(9,6)", precision: 9, scale: 6, nullable: false),
                    hours_label = table.Column<string>(type: "text", nullable: false),
                    categories = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nursery", x => x.id);
                    table.CheckConstraint("ck_nursery_address_not_blank", "btrim(address_line) <> ''");
                    table.CheckConstraint("ck_nursery_categories_not_blank", "btrim(categories) <> ''");
                    table.CheckConstraint("ck_nursery_hours_not_blank", "btrim(hours_label) <> ''");
                    table.CheckConstraint("ck_nursery_latitude", "latitude BETWEEN -90 AND 90");
                    table.CheckConstraint("ck_nursery_longitude", "longitude BETWEEN -180 AND 180");
                    table.CheckConstraint("ck_nursery_name_not_blank", "btrim(name) <> ''");
                });

            migrationBuilder.CreateTable(
                name: "plant_compatibility",
                schema: "garden",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    species_a_id = table.Column<Guid>(type: "uuid", nullable: false),
                    species_b_id = table.Column<Guid>(type: "uuid", nullable: false),
                    relationship_type = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plant_compatibility", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "plant_observation",
                schema: "garden",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    plant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    health_assessment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_plant_observation", x => x.id);
                    table.CheckConstraint("ck_plant_observation_note", "btrim(note) <> ''");
                    table.ForeignKey(
                        name: "fk_plant_observation_app_user_author_user_id",
                        column: x => x.author_user_id,
                        principalSchema: "accounts",
                        principalTable: "app_user",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_plant_observation_health_assessment_health_assessment_id",
                        column: x => x.health_assessment_id,
                        principalSchema: "guidance",
                        principalTable: "health_assessment",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_plant_observation_plant_plant_id",
                        column: x => x.plant_id,
                        principalSchema: "garden",
                        principalTable: "plant",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "notification_category_preference",
                schema: "inbox",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    category = table.Column<string>(type: "text", nullable: false),
                    push_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    email_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    telegram_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notification_category_preference", x => x.id);
                    table.CheckConstraint("ck_notification_category_preference_category", "category IN ('weather', 'plant_risks', 'watering', 'maintenance', 'sensors', 'weekly_summary')");
                    table.ForeignKey(
                        name: "fk_notification_category_preference_notification_preferences_u",
                        column: x => x.user_id,
                        principalSchema: "inbox",
                        principalTable: "notification_preferences",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "nursery_review",
                schema: "garden",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nursery_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_name = table.Column<string>(type: "text", nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false),
                    comment = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nursery_review", x => x.id);
                    table.CheckConstraint("ck_nursery_review_author_not_blank", "btrim(author_name) <> ''");
                    table.CheckConstraint("ck_nursery_review_comment_not_blank", "btrim(comment) <> ''");
                    table.CheckConstraint("ck_nursery_review_rating", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "fk_nursery_review_nursery_nursery_id",
                        column: x => x.nursery_id,
                        principalSchema: "garden",
                        principalTable: "nursery",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "garden",
                table: "nursery",
                columns: new[] { "id", "address_line", "archived_at", "categories", "created_at", "hours_label", "latitude", "longitude", "name" },
                values: new object[,]
                {
                    { new Guid("a1111111-1111-4111-8111-111111111111"), "Av. Santa Fe 3421, Palermo, CABA", null, "Plantas de interior,Sustratos y abonos", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 19:30", -34.588700m, -58.415800m, "Vivero orgánico EcoSemilla" },
                    { new Guid("a2222222-2222-4222-8222-222222222222"), "Honduras 4780, Palermo, CABA", null, "Plantas de interior,Macetas", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 18:30", -34.581000m, -58.436000m, "Vivero La Raíz" },
                    { new Guid("a3333333-3333-4333-8333-333333333333"), "Gorriti 5120, Palermo, CABA", null, "Plantines de huerta,Semillas y tierra", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 20:00", -34.606500m, -58.424500m, "Jardín botánico de suministros" },
                    { new Guid("a4444444-4444-4444-8444-444444444444"), "Av. Cabildo 2200, Belgrano, CABA", null, "Árboles,Plantas de exterior", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 19:00", -34.562800m, -58.458000m, "Vivero Norte" },
                    { new Guid("a5555555-5555-4555-8555-555555555555"), "Obispo Trejo 1200, Córdoba", null, "Plantas de interior,Sustratos y abonos", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 19:00", -31.424000m, -64.186000m, "Vivero Nueva Córdoba" },
                    { new Guid("a6666666-6666-4666-8666-666666666666"), "Av. Poeta Lugones 250, Córdoba", null, "Plantines de huerta", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 18:00", -31.410000m, -64.175000m, "Vivero General Paz" },
                    { new Guid("a7777777-7777-4777-8777-777777777777"), "San Martín 1400, Rosario", null, "Plantas de interior,Macetas", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 19:30", -32.948500m, -60.644000m, "Vivero Pichincha" },
                    { new Guid("a8888888-8888-4888-8888-888888888888"), "Bv. Wilde 1800, Rosario", null, "Árboles,Semillas y tierra", new DateTimeOffset(new DateTime(2026, 9, 1, 12, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Abierto · cierra 18:30", -32.930000m, -60.670000m, "Vivero Fisherton" }
                });

            migrationBuilder.InsertData(
                schema: "garden",
                table: "nursery_review",
                columns: new[] { "id", "author_name", "comment", "created_at", "nursery_id", "rating" },
                values: new object[,]
                {
                    { new Guid("b1111111-1111-4111-8111-111111111111"), "Mariana R.", "Buena variedad de plantas de interior y sustratos. Me ayudaron a elegir una planta para un ambiente con poca luz.", new DateTimeOffset(new DateTime(2026, 10, 2, 18, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a1111111-1111-4111-8111-111111111111"), 5 },
                    { new Guid("b2222222-2222-4222-8222-222222222222"), "Lucas P.", "Buen asesoramiento y precios claros. El sábado estaba lleno, pero atendieron rápido.", new DateTimeOffset(new DateTime(2026, 9, 12, 15, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a1111111-1111-4111-8111-111111111111"), 4 },
                    { new Guid("b3333333-3333-4333-8333-333333333333"), "Sofía M.", "Maceta y planta salieron sanas. Volvería a comprar el sustrato.", new DateTimeOffset(new DateTime(2026, 10, 2, 18, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a2222222-2222-4222-8222-222222222222"), 5 },
                    { new Guid("b4444444-4444-4444-8444-444444444444"), "Ana G.", "Conseguí plantines de huerta y tierra en el mismo lugar.", new DateTimeOffset(new DateTime(2026, 9, 12, 15, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a3333333-3333-4333-8333-333333333333"), 5 },
                    { new Guid("b5555555-5555-4555-8555-555555555555"), "Diego F.", "Buena semilla de estación. El local cierra puntual.", new DateTimeOffset(new DateTime(2026, 10, 2, 18, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a3333333-3333-4333-8333-333333333333"), 4 },
                    { new Guid("b6666666-6666-4666-8666-666666666666"), "Valentina S.", "Tienen plantas chicas para balcón y explican el riego.", new DateTimeOffset(new DateTime(2026, 10, 2, 18, 30, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a5555555-5555-4555-8555-555555555555"), 5 },
                    { new Guid("b7777777-7777-4777-8777-777777777777"), "Martín L.", "Buena atención y macetas de varios tamaños.", new DateTimeOffset(new DateTime(2026, 9, 12, 15, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new Guid("a7777777-7777-4777-8777-777777777777"), 4 }
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_species_base_watering_interval",
                schema: "garden",
                table: "species",
                sql: "base_watering_interval_hours IS NULL OR base_watering_interval_hours > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_species_watering_demand",
                schema: "garden",
                table: "species",
                sql: "watering_demand IS NULL OR watering_demand IN ('low', 'medium', 'high', 'unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_plant_watering_interval",
                schema: "garden",
                table: "plant",
                sql: "calculated_watering_interval_hours IS NULL OR calculated_watering_interval_hours > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_plant_watering_source",
                schema: "garden",
                table: "plant",
                sql: "watering_source IN ('catalog', 'fallback', 'sensor', 'user')");

            migrationBuilder.CreateIndex(
                name: "ix_notification_telegram_pending",
                schema: "inbox",
                table: "notifications",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true },
                filter: "resolved_at IS NULL AND sent_via_telegram = false AND telegram_attempts < 3");

            migrationBuilder.CreateIndex(
                name: "ux_notification_active_weather_forecast",
                schema: "inbox",
                table: "notifications",
                columns: new[] { "target_id", "expected_at" },
                unique: true,
                filter: "source_type = 'weather' AND expected_at IS NOT NULL AND resolved_at IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_notification_telegram_attempts",
                schema: "inbox",
                table: "notifications",
                sql: "telegram_attempts >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_health_assessment_photo_id",
                schema: "guidance",
                table: "health_assessment",
                column: "photo_id");

            migrationBuilder.CreateIndex(
                name: "ux_health_assessment_registration",
                schema: "guidance",
                table: "health_assessment",
                column: "plant_id",
                unique: true,
                filter: "trigger_code = 'registration'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_health_assessment_trigger",
                schema: "guidance",
                table: "health_assessment",
                sql: "trigger_code IS NULL OR trigger_code IN ('registration', 'sensor', 'photo_diagnosis')");

            migrationBuilder.CreateIndex(
                name: "uq_api_usage_dailies_api_name_date",
                schema: "guidance",
                table: "api_usage_dailies",
                columns: new[] { "api_name", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_interest_item_owner_created",
                schema: "garden",
                table: "interest_item",
                columns: new[] { "owner_user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ux_interest_item_owner_plant",
                schema: "garden",
                table: "interest_item",
                columns: new[] { "owner_user_id", "common_name", "scientific_name" });

            migrationBuilder.CreateIndex(
                name: "ix_notification_category_preference_user",
                schema: "inbox",
                table: "notification_category_preference",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ux_notification_category_preference_user_category",
                schema: "inbox",
                table: "notification_category_preference",
                columns: new[] { "user_id", "category" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_nursery_review_nursery",
                schema: "garden",
                table: "nursery_review",
                column: "nursery_id");

            migrationBuilder.CreateIndex(
                name: "ix_plant_observation_assessment_time",
                schema: "garden",
                table: "plant_observation",
                columns: new[] { "health_assessment_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_plant_observation_author_user_id",
                schema: "garden",
                table: "plant_observation",
                column: "author_user_id");

            migrationBuilder.CreateIndex(
                name: "ix_plant_observation_plant_id",
                schema: "garden",
                table: "plant_observation",
                column: "plant_id");

            migrationBuilder.AddForeignKey(
                name: "fk_health_assessment_plant_photos_photo_id",
                schema: "guidance",
                table: "health_assessment",
                column: "photo_id",
                principalSchema: "garden",
                principalTable: "plant_photo",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_health_assessment_plant_photos_photo_id",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropTable(
                name: "api_usage_dailies",
                schema: "guidance");

            migrationBuilder.DropTable(
                name: "interest_item",
                schema: "garden");

            migrationBuilder.DropTable(
                name: "notification_category_preference",
                schema: "inbox");

            migrationBuilder.DropTable(
                name: "nursery_review",
                schema: "garden");

            migrationBuilder.DropTable(
                name: "plant_compatibility",
                schema: "garden");

            migrationBuilder.DropTable(
                name: "plant_observation",
                schema: "garden");

            migrationBuilder.DropTable(
                name: "notification_preferences",
                schema: "inbox");

            migrationBuilder.DropTable(
                name: "nursery",
                schema: "garden");

            migrationBuilder.DropCheckConstraint(
                name: "ck_species_base_watering_interval",
                schema: "garden",
                table: "species");

            migrationBuilder.DropCheckConstraint(
                name: "ck_species_watering_demand",
                schema: "garden",
                table: "species");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plant_watering_interval",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropCheckConstraint(
                name: "ck_plant_watering_source",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropIndex(
                name: "ix_notification_telegram_pending",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ux_notification_active_weather_forecast",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropCheckConstraint(
                name: "ck_notification_telegram_attempts",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropIndex(
                name: "ix_health_assessment_photo_id",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropIndex(
                name: "ux_health_assessment_registration",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropCheckConstraint(
                name: "ck_health_assessment_trigger",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "base_watering_interval_hours",
                schema: "garden",
                table: "species");

            migrationBuilder.DropColumn(
                name: "watering_criterion",
                schema: "garden",
                table: "species");

            migrationBuilder.DropColumn(
                name: "watering_demand",
                schema: "garden",
                table: "species");

            migrationBuilder.DropColumn(
                name: "calculated_watering_interval_hours",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "cotyledons_unfolded_at",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "seedling_started_at",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "stem_hardened_at",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "transplanted_at",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "true_leaves_appeared_at",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "watering_source",
                schema: "garden",
                table: "plant");

            migrationBuilder.DropColumn(
                name: "expected_at",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "sent_via_push",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "sent_via_telegram",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "telegram_attempts",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "telegram_last_error",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "telegram_sent_at",
                schema: "inbox",
                table: "notifications");

            migrationBuilder.DropColumn(
                name: "condition_label",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "light_percent",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "photo_id",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "soil_moisture",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "temperature_c",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "trigger_code",
                schema: "guidance",
                table: "health_assessment");

            migrationBuilder.DropColumn(
                name: "role",
                schema: "accounts",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "telegram_linked_at",
                schema: "accounts",
                table: "app_user");

            migrationBuilder.DropColumn(
                name: "telegram_username",
                schema: "accounts",
                table: "app_user");

            migrationBuilder.CreateIndex(
                name: "ix_notification_user_created",
                schema: "inbox",
                table: "notifications",
                columns: new[] { "user_id", "created_at" },
                descending: new[] { false, true });
        }
    }
}
