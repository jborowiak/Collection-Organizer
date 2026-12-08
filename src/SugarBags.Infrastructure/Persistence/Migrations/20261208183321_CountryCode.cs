using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SugarBags.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CountryCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Country",
                table: "Items");

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                table: "Items",
                type: "character(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Items_CollectionId_CountryCode",
                table: "Items",
                columns: new[] { "CollectionId", "CountryCode" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Items_CollectionId_CountryCode",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                table: "Items");

            migrationBuilder.AddColumn<string>(
                name: "Country",
                table: "Items",
                type: "text",
                nullable: true);
        }
    }
}
