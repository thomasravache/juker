using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Venues.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TermsOfUse : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "terms_acceptances",
                schema: "venues",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    accepted_by = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_terms_acceptances", x => new { x.venue_id, x.version });
                    table.ForeignKey(
                        name: "fk_terms_acceptances_venues_venue_id",
                        column: x => x.venue_id,
                        principalSchema: "venues",
                        principalTable: "venues",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "terms_acceptances",
                schema: "venues");
        }
    }
}
