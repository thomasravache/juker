using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Juker.Modules.Catalog.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DailyCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "checked_at",
                schema: "catalog",
                table: "media",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTimeOffset(new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)));

            migrationBuilder.AddColumn<string>(
                name: "last_channel",
                schema: "catalog",
                table: "media",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_title",
                schema: "catalog",
                table: "media",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "tv_failures",
                schema: "catalog",
                table: "media",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // À mão, como manda a SPEC-0038 (seção 8): a hora da conferência nasce igual à da última importação.
            migrationBuilder.Sql("UPDATE catalog.media SET checked_at = imported_at;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "checked_at",
                schema: "catalog",
                table: "media");

            migrationBuilder.DropColumn(
                name: "last_channel",
                schema: "catalog",
                table: "media");

            migrationBuilder.DropColumn(
                name: "last_title",
                schema: "catalog",
                table: "media");

            migrationBuilder.DropColumn(
                name: "tv_failures",
                schema: "catalog",
                table: "media");
        }
    }
}
