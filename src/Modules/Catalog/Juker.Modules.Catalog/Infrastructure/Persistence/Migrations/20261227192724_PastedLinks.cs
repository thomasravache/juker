using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PastedLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pasted_links",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    night = table.Column<DateOnly>(type: "date", nullable: false),
                    comanda = table.Column<int>(type: "integer", nullable: false),
                    pasted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    is_answered = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pasted_links", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pasted_links_venue_id_night_comanda",
                schema: "catalog",
                table: "pasted_links",
                columns: new[] { "venue_id", "night", "comanda" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pasted_links",
                schema: "catalog");
        }
    }
}
