using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BotanIA.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GoogleNurseryPlaces : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                schema: "garden",
                table: "nursery_review",
                keyColumn: "id",
                keyValues: new object[]
                {
                    new Guid("b1111111-1111-4111-8111-111111111111"),
                    new Guid("b2222222-2222-4222-8222-222222222222"),
                    new Guid("b3333333-3333-4333-8333-333333333333"),
                    new Guid("b4444444-4444-4444-8444-444444444444"),
                    new Guid("b5555555-5555-4555-8555-555555555555"),
                    new Guid("b6666666-6666-4666-8666-666666666666"),
                    new Guid("b7777777-7777-4777-8777-777777777777")
                });

            migrationBuilder.DeleteData(
                schema: "garden",
                table: "nursery",
                keyColumn: "id",
                keyValues: new object[]
                {
                    new Guid("a1111111-1111-4111-8111-111111111111"),
                    new Guid("a2222222-2222-4222-8222-222222222222"),
                    new Guid("a3333333-3333-4333-8333-333333333333"),
                    new Guid("a4444444-4444-4444-8444-444444444444"),
                    new Guid("a5555555-5555-4555-8555-555555555555"),
                    new Guid("a6666666-6666-4666-8666-666666666666"),
                    new Guid("a7777777-7777-4777-8777-777777777777"),
                    new Guid("a8888888-8888-4888-8888-888888888888")
                });

            migrationBuilder.AddColumn<string>(
                name: "google_place_id",
                schema: "garden",
                table: "nursery",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_nursery_google_place",
                schema: "garden",
                table: "nursery",
                column: "google_place_id",
                unique: true,
                filter: "google_place_id IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_nursery_google_place",
                schema: "garden",
                table: "nursery");

            migrationBuilder.DropColumn(
                name: "google_place_id",
                schema: "garden",
                table: "nursery");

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
        }
    }
}
