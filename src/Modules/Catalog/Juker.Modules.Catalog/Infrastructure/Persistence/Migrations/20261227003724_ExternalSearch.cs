using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExternalSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_external",
                schema: "catalog",
                table: "media",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "external_refusals",
                schema: "catalog",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_external_refusals", x => x.venue_id);
                });

            migrationBuilder.CreateTable(
                name: "external_searches",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    night = table.Column<DateOnly>(type: "date", nullable: false),
                    comanda = table.Column<int>(type: "integer", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    key = table.Column<string>(type: "text", nullable: false),
                    is_spent = table.Column<bool>(type: "boolean", nullable: false),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    media_ids = table.Column<Guid[]>(type: "uuid[]", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_external_searches", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "saved_results",
                schema: "catalog",
                columns: table => new
                {
                    key = table.Column<string>(type: "text", nullable: false),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_ids = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saved_results", x => x.key);
                });

            migrationBuilder.CreateTable(
                name: "sent_searches",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    quota_ended = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sent_searches", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_external_searches_venue_id_night_comanda",
                schema: "catalog",
                table: "external_searches",
                columns: new[] { "venue_id", "night", "comanda" });

            migrationBuilder.CreateIndex(
                name: "ix_sent_searches_sent_at",
                schema: "catalog",
                table: "sent_searches",
                column: "sent_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "external_refusals",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "external_searches",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "saved_results",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "sent_searches",
                schema: "catalog");

            migrationBuilder.DropColumn(
                name: "is_external",
                schema: "catalog",
                table: "media");
        }
    }
}
