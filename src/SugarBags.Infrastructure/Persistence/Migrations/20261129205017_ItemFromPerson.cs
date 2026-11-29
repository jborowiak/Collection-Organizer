using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SugarBags.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ItemFromPerson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Brand",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Items");

            migrationBuilder.AddColumn<Guid>(
                name: "FromPersonId",
                table: "Items",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "People",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_People", x => x.Id);
                });

            // One person per name, ignoring upper and lower case (EF cannot describe an expression index).

            migrationBuilder.Sql("""CREATE UNIQUE INDEX "IX_People_Name" ON "People" (lower("Name"));""");


            migrationBuilder.CreateIndex(
                name: "IX_Items_FromPersonId",
                table: "Items",
                column: "FromPersonId");

            migrationBuilder.AddForeignKey(
                name: "FK_Items_People_FromPersonId",
                table: "Items",
                column: "FromPersonId",
                principalTable: "People",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Items_People_FromPersonId",
                table: "Items");

            migrationBuilder.DropTable(
                name: "People");

            migrationBuilder.DropIndex(
                name: "IX_Items_FromPersonId",
                table: "Items");

            migrationBuilder.DropColumn(
                name: "FromPersonId",
                table: "Items");

            migrationBuilder.AddColumn<string>(
                name: "Brand",
                table: "Items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "Items",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "Items",
                type: "text",
                nullable: true);
        }
    }
}
