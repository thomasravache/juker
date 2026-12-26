using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Playback.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPlayback : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "playback");

            migrationBuilder.CreateTable(
                name: "players",
                schema: "playback",
                columns: table => new
                {
                    venue_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: true),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    problem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    paused_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    position_of = table.Column<Guid>(type: "uuid", nullable: true),
                    position = table.Column<TimeSpan>(type: "interval", nullable: false),
                    still_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    suspects = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    retry_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_players", x => x.venue_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_players_token_hash",
                schema: "playback",
                table: "players",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "players",
                schema: "playback");
        }
    }
}
