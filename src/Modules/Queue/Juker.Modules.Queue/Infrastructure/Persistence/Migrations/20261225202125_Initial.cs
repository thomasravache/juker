using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Juker.Modules.Queue.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "queue");

            migrationBuilder.CreateSequence(
                name: "start_order",
                schema: "queue");

            migrationBuilder.CreateTable(
                name: "blocks",
                schema: "queue",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    night = table.Column<DateOnly>(type: "date", nullable: false),
                    comanda = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_blocks", x => new { x.venue_id, x.night, x.comanda });
                });

            migrationBuilder.CreateTable(
                name: "pauses",
                schema: "queue",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    night = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pauses", x => x.venue_id);
                });

            migrationBuilder.CreateTable(
                name: "requests",
                schema: "queue",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    night = table.Column<DateOnly>(type: "date", nullable: false),
                    comanda = table.Column<int>(type: "integer", nullable: true),
                    device_id = table.Column<Guid>(type: "uuid", nullable: true),
                    requested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    media_id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider = table.Column<string>(type: "text", nullable: false),
                    external_id = table.Column<string>(type: "text", nullable: false),
                    title = table.Column<string>(type: "text", nullable: false),
                    artist = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    duration = table.Column<TimeSpan>(type: "interval", nullable: false),
                    thumbnail = table.Column<string>(type: "text", nullable: true),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    start_order = table.Column<long>(type: "bigint", nullable: true),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    finished_night = table.Column<DateOnly>(type: "date", nullable: true),
                    finish_reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    removed_by_guest = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_requests", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_requests_venue_id",
                schema: "queue",
                table: "requests",
                column: "venue_id",
                unique: true,
                filter: "started_at IS NOT NULL AND finished_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_requests_venue_id_finished_night_comanda_finished_at",
                schema: "queue",
                table: "requests",
                columns: new[] { "venue_id", "finished_night", "comanda", "finished_at" });

            migrationBuilder.CreateIndex(
                name: "ix_requests_venue_id_media_id_finished_at",
                schema: "queue",
                table: "requests",
                columns: new[] { "venue_id", "media_id", "finished_at" },
                filter: "start_order IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_requests_venue_id_night_sequence",
                schema: "queue",
                table: "requests",
                columns: new[] { "venue_id", "night", "sequence" },
                filter: "started_at IS NULL AND finished_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_requests_venue_id_night_start_order",
                schema: "queue",
                table: "requests",
                columns: new[] { "venue_id", "night", "start_order" },
                filter: "start_order IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "blocks",
                schema: "queue");

            migrationBuilder.DropTable(
                name: "pauses",
                schema: "queue");

            migrationBuilder.DropTable(
                name: "requests",
                schema: "queue");

            migrationBuilder.DropSequence(
                name: "start_order",
                schema: "queue");
        }
    }
}
