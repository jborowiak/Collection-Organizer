using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SugarBags.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PhotoUprightBlob : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UprightBlob",
                table: "ItemPhotos",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "UprightBlob",
                table: "ItemPhotos");
        }
    }
}
