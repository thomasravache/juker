using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Venues.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Karaoke : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "rules_karaoke",
                schema: "venues",
                table: "venues",
                type: "boolean",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "rules_karaoke",
                schema: "venues",
                table: "venues");
        }
    }
}
