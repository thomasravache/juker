using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Venues.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExternalSearches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "rules_external_searches_per_comanda",
                schema: "venues",
                table: "venues",
                type: "integer",
                nullable: false,
                defaultValue: 5);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "rules_external_searches_per_comanda",
                schema: "venues",
                table: "venues");
        }
    }
}
