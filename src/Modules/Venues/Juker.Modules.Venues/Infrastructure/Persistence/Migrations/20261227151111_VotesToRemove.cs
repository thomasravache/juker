using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Venues.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class VotesToRemove : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "rules_votes_to_remove",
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
                name: "rules_votes_to_remove",
                schema: "venues",
                table: "venues");
        }
    }
}
