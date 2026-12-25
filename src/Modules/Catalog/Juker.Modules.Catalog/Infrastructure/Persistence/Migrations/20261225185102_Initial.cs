using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "catalog");

            migrationBuilder.CreateTable(
                name: "media",
                schema: "catalog",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    artist = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    available = table.Column<bool>(type: "boolean", nullable: false),
                    imported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "house_playlist",
                schema: "catalog",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_house_playlist", x => new { x.venue_id, x.media_id });
                    table.ForeignKey(
                        name: "fk_house_playlist_media_media_id",
                        column: x => x.media_id,
                        principalSchema: "catalog",
                        principalTable: "media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "media_bans",
                schema: "catalog",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_media_bans", x => new { x.venue_id, x.media_id });
                    table.ForeignKey(
                        name: "fk_media_bans_media_media_id",
                        column: x => x.media_id,
                        principalSchema: "catalog",
                        principalTable: "media",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_house_playlist_media_id",
                schema: "catalog",
                table: "house_playlist",
                column: "media_id");

            migrationBuilder.CreateIndex(
                name: "ix_media_external_id",
                schema: "catalog",
                table: "media",
                column: "external_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_media_bans_media_id",
                schema: "catalog",
                table: "media_bans",
                column: "media_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "house_playlist",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "media_bans",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "media",
                schema: "catalog");
        }
    }
}
