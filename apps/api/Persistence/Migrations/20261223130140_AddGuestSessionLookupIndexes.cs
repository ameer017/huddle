using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGuestSessionLookupIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_GuestSessions_IdleExpiresAt",
                table: "GuestSessions",
                column: "IdleExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_GuestSessions_LinkedUserId",
                table: "GuestSessions",
                column: "LinkedUserId");

            migrationBuilder.CreateIndex(
                name: "IX_GuestSessions_TokenHash",
                table: "GuestSessions",
                column: "TokenHash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GuestSessions_IdleExpiresAt",
                table: "GuestSessions");

            migrationBuilder.DropIndex(
                name: "IX_GuestSessions_LinkedUserId",
                table: "GuestSessions");

            migrationBuilder.DropIndex(
                name: "IX_GuestSessions_TokenHash",
                table: "GuestSessions");
        }
    }
}
