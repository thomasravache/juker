using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class KaraokeSearches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "karaoke",
                schema: "catalog",
                table: "external_searches",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "karaoke",
                schema: "catalog",
                table: "external_searches");
        }
    }
}
