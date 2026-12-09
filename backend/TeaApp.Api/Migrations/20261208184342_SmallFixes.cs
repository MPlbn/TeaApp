using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TeaApp.Api.Migrations
{
    /// <inheritdoc />
    public partial class SmallFixes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RequestSet_OwnerId",
                table: "RequestSet");

            migrationBuilder.CreateIndex(
                name: "IX_RequestSet_OwnerId_CreatedAt",
                table: "RequestSet",
                columns: new[] { "OwnerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RequestSet_Status_CreatedAt",
                table: "RequestSet",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RequestSet_OwnerId_CreatedAt",
                table: "RequestSet");

            migrationBuilder.DropIndex(
                name: "IX_RequestSet_Status_CreatedAt",
                table: "RequestSet");

            migrationBuilder.CreateIndex(
                name: "IX_RequestSet_OwnerId",
                table: "RequestSet",
                column: "OwnerId");
        }
    }
}
