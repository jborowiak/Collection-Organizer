using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SugarBags.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PersonOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "OwnerId",
                table: "People",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // People saved before they had owners: each goes to a user whose item names them; those
            // no item names have no owner to go to.
            migrationBuilder.Sql("""
                UPDATE "People" p SET "OwnerId" = c."OwnerId"
                FROM "Items" i JOIN "Collections" c ON c."Id" = i."CollectionId"
                WHERE i."FromPersonId" = p."Id";
                DELETE FROM "People" WHERE "OwnerId" = '00000000-0000-0000-0000-000000000000';
                """);

            // A name is now unique per user (EF cannot describe an expression index).
            migrationBuilder.Sql("""
                DROP INDEX "IX_People_Name";
                CREATE UNIQUE INDEX "IX_People_Owner_Name" ON "People" ("OwnerId", lower("Name"));
                """);

            migrationBuilder.CreateIndex(
                name: "IX_People_OwnerId",
                table: "People",
                column: "OwnerId");

            migrationBuilder.AddForeignKey(
                name: "FK_People_Users_OwnerId",
                table: "People",
                column: "OwnerId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Fails if two users have a person of the same name.
            migrationBuilder.Sql("""
                DROP INDEX "IX_People_Owner_Name";
                CREATE UNIQUE INDEX "IX_People_Name" ON "People" (lower("Name"));
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_People_Users_OwnerId",
                table: "People");

            migrationBuilder.DropIndex(
                name: "IX_People_OwnerId",
                table: "People");

            migrationBuilder.DropColumn(
                name: "OwnerId",
                table: "People");
        }
    }
}
