using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SugarBags.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveSoftDeleteCopiesAndOcr : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Items that were only marked as deleted are removed for good, with their photos' rows;
            // without this they would come back. Their files stay in storage.
            migrationBuilder.Sql("""DELETE FROM "Items" WHERE "DeletedAt" IS NOT NULL;""");

            migrationBuilder.DropColumn(
                name: "CopiesOwned",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "DeletedAt",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "OcrText",
                table: "Items");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CopiesOwned",
                table: "Items",
                type: "integer",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeletedAt",
                table: "Items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OcrText",
                table: "Items",
                type: "text",
                nullable: true);
        }
    }
}
