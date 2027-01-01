using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserBlocksAndMutes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserBlocks",
                columns: table => new
                {
                    BlockerGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BlockedGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBlocks", x => new { x.BlockerGuestSessionId, x.BlockedGuestSessionId });
                    table.ForeignKey(
                        name: "FK_UserBlocks_GuestSessions_BlockedGuestSessionId",
                        column: x => x.BlockedGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserBlocks_GuestSessions_BlockerGuestSessionId",
                        column: x => x.BlockerGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserMutes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    RoomId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MutedGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    MutedByGuestSessionId = table.Column<Guid>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserMutes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserMutes_GuestSessions_MutedByGuestSessionId",
                        column: x => x.MutedByGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserMutes_GuestSessions_MutedGuestSessionId",
                        column: x => x.MutedGuestSessionId,
                        principalTable: "GuestSessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UserMutes_Rooms_RoomId",
                        column: x => x.RoomId,
                        principalTable: "Rooms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_BlockedGuestSessionId",
                table: "UserBlocks",
                column: "BlockedGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserMutes_MutedByGuestSessionId",
                table: "UserMutes",
                column: "MutedByGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserMutes_MutedGuestSessionId",
                table: "UserMutes",
                column: "MutedGuestSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_UserMutes_RoomId_MutedByGuestSessionId_MutedGuestSessionId",
                table: "UserMutes",
                columns: new[] { "RoomId", "MutedByGuestSessionId", "MutedGuestSessionId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserBlocks");

            migrationBuilder.DropTable(
                name: "UserMutes");
        }
    }
}
